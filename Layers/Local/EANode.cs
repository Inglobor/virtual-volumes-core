using Microsoft.Extensions.Logging;
using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Stores;
using WW.VV.Layers.Local.Storage;
using static WW.VV.Content.Perforce.ContentServer.PInvoke.Windows.NativeMethods;

namespace WW.VV.Layers.Local
{
    /// <summary>
    /// Represents Extended Attribute defined on either a file or a dir.
    /// </summary>
    internal class EANode : ICachedContentOwner, ISerializableObject, IDbgEnumInfoSource, IExtendedAttributeAccessor
    {
        private CachedContentManager m_CCM;
        private ChildNode m_Owner;

        private EAStorageMode m_StorageMode = EAStorageMode.None;
        private ulong m_Length;
        private string? m_Content;

        public EANode(IoRequestContext ioRequestContext, ChildNode owner, ObjectName name)
        {
            Name = name;
            
            m_Owner = owner;
            m_CCM = new(m_Owner.Layer, this);
        }

        // TODO!!!
        public ObjectName Name { get; init; }

        private ulong? m_ObjectID;

        public ulong FileID => m_ObjectID ?? 0;

        public ISerializableObject MasterSerializable => this;

        public ISerializableLayer Layer => m_Owner.Layer;

        public ulong ID => FileID;

        public bool IsDeletedObject => false;       // TODO: Ever?

        //public bool Flush(CacheBlock block)
        //{
        //    throw new NotImplementedException();
        //}
        internal bool Flush(IoRequestContext ioRequestContext)
        {
            bool result = m_CCM.AbandonAllCacheBlocks(ioRequestContext);

            m_Content = null;
            m_ObjectID = null;

            // result &= base.Flush(ioRequestContext);

            return result;
        }

        public string GetDescription()
        {
            return $"{Name.Name}";
        }

        public void NotifySerialized(FrameContext frame)
        {
            throw new NotImplementedException();
        }

        public RemovedObjectInfo GetRemovalInfo()
        {
            throw new NotImplementedException();
        }

        //public void Vacate(IoRequestContext? ioRequestContext, CacheBlock block)
        //{
        //    throw new NotImplementedException();
        //}

        // private object m_Lock = new();
        private object Lock => this;
        private List<DummyMaterializer> m_WaitingMaterializers = new();

        internal SystemErrorCode GetAccessorMaterializer(IoRequestContext ioRequestContext, ExtendedAttributeAccessMode accessMode, bool isNew, out IExtendedAttributeAccessorMaterializer? materializer)
        {
            DummyMaterializer localMaterializer = new DummyMaterializer(this);
            bool first;

            lock (Lock)
            {
                first = (m_WaitingMaterializers.Count == 0);
                m_WaitingMaterializers.Add(localMaterializer);
            }

            localMaterializer.Configure(ioRequestContext, first, isNew);
            materializer = localMaterializer;

            return SystemErrorCode.Success;
        }

        private void DestroyMaterializer(IoRequestContext context, DummyMaterializer dummyMaterializer)
        {
            DummyMaterializer? localMaterializer = null;

            lock (Lock)
            {
                m_WaitingMaterializers.Remove(dummyMaterializer);
                localMaterializer = m_WaitingMaterializers.FirstOrDefault();
            }

            if (localMaterializer != null)
            {
                localMaterializer.Configure(context, true, false);
            }
        }

        /// <summary>
        /// Dummy implementation of the accessor only letting in first requestor and failing the wait for all others.
        /// </summary>
        class DummyMaterializer : IExtendedAttributeAccessorMaterializer
        {
            // TODO: This should either be disposable or use ioRC-based wait handle

            public DummyMaterializer(EANode owner)
            {
                m_Owner = owner;
            }

            private readonly EANode m_Owner;
            private readonly ManualResetEventSlim m_WaitHandle = new(false);

            private bool m_IsNew;
            private bool m_IsOwning;

            internal void Configure(IoRequestContext ioRequestContext, bool ownsAccess, bool isNew)
            {
                m_IsNew = isNew;
                m_IsOwning = ownsAccess;
            }

            public IExtendedAttributeAccessor? Accessor => m_IsOwning ? m_Owner : null;

            public bool CreatedNew => m_IsNew;

            public bool Wait()
            {
                if (m_IsOwning)
                {
                    return true;
                }

                m_WaitHandle.Wait();

                return false;
            }

            internal void Release()
            {
                if (m_IsOwning == false)
                {
                    m_WaitHandle.Set();
                }
            }

            public void Destroy(IIoRequestContext context)
            {
                // Tell owner to forget about this materializer and let another one in
                m_Owner.DestroyMaterializer((IoRequestContext) context, this);
            }
        }

        internal ExtendedAttributeEnumInfo GetEnumInfo(IoRequestContext ioRequestContext)
        {
            return new() { DbgObject = this, Name = Name };
        }

        #warning TODO: Support for IO & serialization!


        #region EA IO interface
        public SystemErrorCode GetLength(IIoRequestContext ioRequestContext, out ulong length)
        {
            lock (Lock)
            {
                length = m_Length;
            }

            return SystemErrorCode.Success;
        }

        public SystemErrorCode Read(IIoRequestContext ioRequestContext, nint buffer, ulong bufferLength, out ulong bytesRead)
        {
            switch (m_StorageMode)
            {
                case EAStorageMode.PrivateObject:
                    {
                        if (m_ObjectID.HasValue == false)
                        {
                            bytesRead = 0;

                            m_Owner.Layer.Volume.Logger.LogCritical("EA {Name} with storage mode {Mode} has no object ID", Name, m_StorageMode);

                            return SystemErrorCode.ReadFault;
                        }

                        // Read from the storage object, block by block
                        SystemErrorCode readResult = ReadFromStorageObject((IoRequestContext) ioRequestContext, new((IntPtr) buffer, (nint) bufferLength), bufferLength, out bytesRead);

                        if (readResult != SystemErrorCode.Success)
                        {
                            return readResult;
                        }

                        return SystemErrorCode.Success;
                    }

                case EAStorageMode.MetadataOnly:
                    {
                        if (m_Content == null)
                        {
                            bytesRead = 0;
                        }
                        else
                        {
                            byte[] bytes = Convert.FromBase64String(m_Content);

                            Marshal.Copy(bytes, 0, buffer, (int) Math.Min(bufferLength, (uint) bytes.Length));

                            bytesRead = Math.Min(bufferLength, (uint) bytes.Length);
                        }

                        return SystemErrorCode.Success;
                    }

                default:
                    bytesRead = 0;

                    return SystemErrorCode.ReadFault;
            }
        }

        private SystemErrorCode ReadFromStorageObject(IoRequestContext ioRequestContext, BufferAdapter buffer, ulong length, out ulong bytesRead)
        {
            bytesRead = 0;

            ulong validLength;

            lock (Lock)
            {
                validLength = m_Length;
            }

            ulong currentReadOffset = 0;
            ulong terminalReadOffset = Math.Min(validLength, length);

            if (currentReadOffset >= terminalReadOffset)
            {
                return SystemErrorCode.HandleEOF;
            }

            while (currentReadOffset < terminalReadOffset)
            {
                ulong cacheBlockOffset = currentReadOffset;
                SharedLockTrackingContext? cacheBlockContext = null;
                uint blockBytesRead;

                try
                {
                    cacheBlockContext = m_CCM.GetCacheBlock(ioRequestContext, cacheBlockOffset, out string tag);

                    if (cacheBlockContext == null)
                    {
                        m_Owner.Layer.Volume.Logger.LogError("Local layer: EA node: read failing, file '{Path}': failed to acquire cache block for '{Offset}'. Tag: {Tag}", Name, cacheBlockOffset, tag);

                        return SystemErrorCode.ReadFault;
                    }

                    // Block content is "offset+valid length"
                    ulong actualStartOffset = 0;
                    ulong desiredReadEndOffset = Math.Min(cacheBlockOffset + CacheBlock.FixedSize, terminalReadOffset) - cacheBlockOffset;
                    ulong maximumPossibleEndOffset = Math.Min(cacheBlockOffset + (ulong) cacheBlockContext.Block.ValidBytes, terminalReadOffset) - cacheBlockOffset;
                    ulong actualReadEndOffset = Math.Max(actualStartOffset, maximumPossibleEndOffset);

#warning TODO: Fail if cache block length is not what it should be here

                    uint actualBytesToRead = (uint) (actualReadEndOffset - actualStartOffset);
                    uint desiredBytesToRead = (uint) (desiredReadEndOffset - actualStartOffset);

                    blockBytesRead = desiredBytesToRead;
                    buffer.CopyFrom(cacheBlockContext.Block.Bytes, (uint) actualStartOffset, (uint) bytesRead, actualBytesToRead);

                    if (actualBytesToRead < desiredBytesToRead)
                    {
                        // Zero the remainder of the buffer out
                        buffer.Clear((uint) bytesRead + actualBytesToRead, desiredBytesToRead - actualBytesToRead);
                    }
                }
                finally
                {
                    cacheBlockContext?.Release(ioRequestContext);
                }

                // TODO: Migrate this to other read impls or pull this up to parent type!
                uint blockReadStart = (uint) (0 + bytesRead - cacheBlockOffset);
                uint expectedReadLength = (uint) Math.Min(terminalReadOffset - cacheBlockOffset, CacheBlock.FixedSize) - blockReadStart;

                if (expectedReadLength != blockBytesRead)
                {
                    m_Owner.Layer.Volume.Fail("Read IO inconsistency detected, cache block read provided unexpected amount of data");
                    m_Owner.Layer.Volume.Logger.LogError("Local layer: file node: read failing, file '{Path}': cache block read provided unexpected amount of data", Name);

                    return SystemErrorCode.ReadFault;
                }

                bytesRead += blockBytesRead;
                currentReadOffset = cacheBlockOffset + CacheBlock.FixedSize;
            }

            return SystemErrorCode.Success;
        }

        public SystemErrorCode Write(IIoRequestContext context, nint buffer, ulong bufferLength)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return WriteIntern(ioRequestContext, buffer, bufferLength);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
        private SystemErrorCode WriteIntern(IoRequestContext ioRequestContext, nint buffer, ulong bufferLength)
        {
            if (m_Owner.Layer.Volume.BlockStore.HasCapacityAvailable(ioRequestContext) == false)
            {
                return SystemErrorCode.DiskFull;
            }

            // Decide how to store the value
            const ulong MetadataStorageThreshold = 64;

            EAStorageMode newStorageMode;

            if (bufferLength <= MetadataStorageThreshold)
            {
                newStorageMode = EAStorageMode.MetadataOnly;
            }
            else // if (bufferLength <= CacheBlock.FixedSize / 2)
            {
                newStorageMode = EAStorageMode.PrivateObject;
            }

            if (m_StorageMode != newStorageMode)
            {
                // Clean after previous storage mode
                if (m_StorageMode == EAStorageMode.MetadataOnly)
                {
                    m_Content = null;
                }
                else if (m_StorageMode == EAStorageMode.PrivateObject)
                {
                    if (m_ObjectID.HasValue == false)
                    {
                        m_Owner.Layer.Volume.Logger.LogWarning("EA {Name} with storage mode {Mode} has no object ID", Name, m_StorageMode);
                    }
                    else
                    {
                        // TODO: Error handling? Is this right at all?
                        m_Owner.Layer.Volume.BlockStore.DestroyStorageObject(ioRequestContext, m_ObjectID.Value);
                    }
                }
            }

            // Set the value
            if (newStorageMode == EAStorageMode.MetadataOnly)
            {
                byte[] buffer1 = new byte[bufferLength];

                Marshal.Copy(buffer, buffer1, 0, (int) bufferLength);
                m_Content = Convert.ToBase64String(buffer1.AsSpan());
            }
            else if (newStorageMode == EAStorageMode.PrivateObject)
            {
                if (m_StorageMode == EAStorageMode.PrivateObject)
                {
                    // Trim the storage object?
#warning Implementation missing here - and it cannot even work like this, it has to be length-bound due to frame handling nature
                    // m_StorageObject.ReserveLength
                }
                else
                {
                    m_ObjectID = m_Owner.Layer.Volume.GetObjectID();
                }

                // Write to the storage object, block by block
                SystemErrorCode writeResult = WriteToStorageObject(ioRequestContext, new((IntPtr) buffer, (nint) bufferLength), bufferLength);

                if (writeResult != SystemErrorCode.Success)
                {
                    return writeResult;
                }
            }
            else
            {
                return SystemErrorCode.WriteFault;
            }

            m_Length = bufferLength;
            m_StorageMode = newStorageMode;
            m_Owner.RegisterForSerialization(ioRequestContext);

            return SystemErrorCode.Success;
        }

        private SystemErrorCode WriteToStorageObject(IoRequestContext ioRequestContext, BufferAdapter buffer, ulong bufferLength)
        {
            ulong effectiveFileOffset = 0;
            ulong currentWriteOffset = 0;
            ulong terminalWriteOffset = bufferLength;
            ulong currentCacheBlockOffset = 0;
            uint bytesWritten = 0;
            bool localContentUpdated = false;

            while (currentCacheBlockOffset < terminalWriteOffset)
            {
                SharedLockTrackingContext? cacheBlockContext = null;
                uint blockBytesWritten;

                try
                {
                    cacheBlockContext = m_CCM.GetCacheBlock(ioRequestContext, currentCacheBlockOffset, out string tag);

                    if (cacheBlockContext == null)
                    {
                        m_Owner.Layer.Volume.Logger.LogError("Failed to get cache block while writing EA {Name} at offset {Offset}", Name, currentCacheBlockOffset);
                        m_Owner.Layer.Volume.Fail($"Failed to get cache block while writing EA {Name} at offset {currentCacheBlockOffset}");

                        return SystemErrorCode.WriteFault;
                    }

                    // Block content is "offset+valid length"
                    uint actualStartOffset = (uint) (Math.Max(currentCacheBlockOffset, effectiveFileOffset) - currentCacheBlockOffset);
                    ulong maximumPossibleEndOffset = Math.Min(currentCacheBlockOffset + CacheBlock.FixedSize, terminalWriteOffset) - currentCacheBlockOffset;
                    ulong actualEndOffset = Math.Max(actualStartOffset, maximumPossibleEndOffset);

                    blockBytesWritten = (uint) (actualEndOffset - actualStartOffset);

                    if (cacheBlockContext.Block.SynchronizeToFrame(ioRequestContext) == false)
                    {
                        m_Owner.Layer.Volume.Logger.LogError("Failed to synchronize cache block while writing EA {Name} at offset {Offset}", Name, currentCacheBlockOffset);
                        m_Owner.Layer.Volume.Fail($"Failed to synchronize cache block while writing EA {Name} at offset {currentCacheBlockOffset}");

                        return SystemErrorCode.WriteFault;
                    }

                    // Nicer...
                    uint blockBytesToConsider = cacheBlockContext.Block.ValidBytes;
                    uint blockWriteEndOffset = actualStartOffset + blockBytesWritten;

                    if (buffer.CopyToIfNecessary(cacheBlockContext.Block.Bytes, bytesWritten, actualStartOffset, blockBytesWritten, blockBytesToConsider) || (cacheBlockContext.Block.ValidBytes < blockWriteEndOffset))
                    {
                        // Mark the block as dirty as contents differed
                        // OR
                        // No contant changes but new valid range is beyond previous one -> this needs to be serialized as well since underlying data have to exist for subsequent reads
                        cacheBlockContext.Block.ValidBytes = Math.Max(cacheBlockContext.Block.ValidBytes, blockWriteEndOffset);
                        cacheBlockContext.Block.TmpHandleWrite();

                        if (cacheBlockContext.Block.RegisterForSerialization(ioRequestContext) == false)
                        {
                            m_Owner.Layer.Volume.Logger.LogError("Failed to register cache block for serialization while writing EA {Name} at offset {Offset}", Name, currentCacheBlockOffset);
                            m_Owner.Layer.Volume.Fail($"Failed to register cache block for serialization while writing EA {Name} at offset {currentCacheBlockOffset}");

                            return SystemErrorCode.WriteFault;
                        }

                        ioRequestContext.Cache.TmpNotifyWrite(cacheBlockContext.Block);

                        localContentUpdated = true;
                    }
                    else
                    {
                        m_Owner.Layer.Volume.Logger.LogTrace("While writing EA {Name} at {Offset}+{Length}: block write skipped as no write was necessary", Name, currentCacheBlockOffset, actualStartOffset);
                    }
                }
                finally
                {
                    cacheBlockContext?.Release(ioRequestContext);
                }

                bytesWritten += blockBytesWritten;
                currentCacheBlockOffset += CacheBlock.FixedSize;
            }

            if (localContentUpdated)
            {
                m_Owner.RegisterForSerialization(ioRequestContext);
            }

            return SystemErrorCode.Success;
        }

        public SystemErrorCode Delete(IIoRequestContext context)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return DeleteIntern(ioRequestContext);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
        private SystemErrorCode DeleteIntern(IoRequestContext ioRequestContext)
        {
            // Tell parent to nuke this & free up all resources, e.g. storage object
            return m_Owner.DeleteEA(ioRequestContext, this);
        }

        public void Release()
        {
            // Release blocked materializers
            lock (Lock)
            {
                foreach (var materializer in m_WaitingMaterializers)
                {
                    materializer.Release();
                }
            }
        }

        public bool ReadToCacheBlock(IoRequestContext ioRequestContext, CacheBlock block, ulong cacheBlockOffset)
        {
            if (m_StorageMode != EAStorageMode.PrivateObject)
            {
                // m_Owner.Layer.Volume.Logger.LogWarning("Unexpected EA storage mode: {Mode}", m_StorageMode);

                block.ValidBytes = 0;

                return true;
            }

            // The content has to be local -> read from storage
            ulong vdl;

            lock (Lock)
            {
                vdl = m_Length;
            }

            if (cacheBlockOffset >= vdl)
            {
                block.ValidBytes = 0;

                return true;
            }

            if (m_Owner.Layer.Volume.Storage.TryRead(m_Owner.Layer, FileID, block.Bytes, cacheBlockOffset, CacheBlock.FixedSize, out uint bytesRead) == true)
            {
                block.ValidBytes = bytesRead;

                return true;
            }

            IStorageObject? storageObject = GetStorageObject(ioRequestContext);

            if (storageObject == null)
            {
                m_Owner.Layer.Volume.Logger.LogError("ReadToCacheBlock: failed to get storage object for EA '{Name}'", Name);

                block.ValidBytes = 0;

                return false;
            }

            // TODO: Make use of the error code
            bool ioResult = storageObject.Read(block.Bytes, cacheBlockOffset, CacheBlock.FixedSize, out bytesRead, out SystemErrorCode errorCode, m_Owner.Layer.Volume.Logger);

            block.ValidBytes = bytesRead;

            if (ioResult == false)
            {
                m_Owner.Layer.Volume.Logger.LogError("ReadToCacheBlock: '{Name}': failed to read from storage object: '{Error}'", Name, errorCode);
            }

            return ioResult;
        }
        #endregion

        public ExtendedAttributeDescriptor GetDescriptor()
        {
            return new()
            {
                Name = Name.Name,
                StorageMode = m_StorageMode,
                FileID = FileID,
                Content = m_Content,
                Length = m_Length,
            };
        }

        public void InitializeFromDescriptor(IoRequestContext context, ExtendedAttributeDescriptor descriptor)
        {
            lock (Lock)
            {
                m_ObjectID = descriptor.FileID;
                // Name = context descriptor.ValidDataLength;
                m_Length = descriptor.Length;

                m_Content = descriptor.Content;
                // m_FileID = SecurityAttributes.LoadFromDescriptor(descriptor.Security);

                m_StorageMode = descriptor.StorageMode;
            }
        }


        private IStorageObject? m_StorageObject;
        private bool m_StorageObjectLoadPending;

        private IStorageObject? GetStorageObject(IoRequestContext ioRequestContext)
        {
            if (m_ObjectID == null)
            {
                return null;
            }

            while (true)
            {
                bool doFetch = false;

                lock (Lock)
                {
                    //if (m_IsDeletedObject)
                    //{
                    //    Debug.Assert(false);

                    //    return null;
                    //}

                    if (m_StorageObject != null)
                    {
                        // TODO: Yield accessor with a lifetime?
                        //m_StorageObject.AddRef();

                        return m_StorageObject;
                    }

                    if (m_StorageObjectLoadPending == false)
                    {
                        doFetch = true;
                        m_StorageObjectLoadPending = true;
                    }
                }

                if (doFetch)
                {
                    var storageObject = m_Owner.Layer.Volume.BlockStore.GetStorageObject(ioRequestContext, m_ObjectID.Value);

                    lock (Lock)
                    {
                        m_StorageObject = storageObject;
                        m_StorageObjectLoadPending = false;

                        return m_StorageObject;
                    }
                }
                else
                {
                    // TODO.. 
                    Thread.Yield();
                }
            }
        }
    }
}
