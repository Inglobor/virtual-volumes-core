using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Security;
using System.Xml.Linq;

using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Core.Stores;
using WW.VV.Layers.Local.Storage;

namespace WW.VV.Layers.Local
{
    internal class FileNode : ChildNode, ICachedContentOwner
    {
        private CachedContentManager m_CCM;

        public FileNode(Layer layer, DirectoryNode parent, CanonicObjectName name) :
            base(layer, parent, name)
        {
            m_ObjectID = layer.Volume.GetObjectID();
            m_CreationTime = m_LastAccessTime = m_LastWriteTime = DateTime.Now.ToUniversalTime();

            m_HasExplicitAttributes = true;

            m_CCM = new(layer, this);
        }

        /// <summary>
        /// This guards access to file information - ranges, dates, ..
        /// </summary>
        //private readonly object m_LockObject = new object();
        private ulong m_EndOfFile = 0;
        // private ulong m_AllocationSize = 0;

        /// <summary>
        /// If set, the EOF defined via m_EndOfFile is valid regardless presence of derived content source.
        /// </summary>
        private bool m_ExplicitEndOfFile = false;

        private RangeSet m_LocalContent = new();    // TODO: Should this exist _always_?

        public override ulong EffectiveID => m_InstantiatedSourceAccessor?.ObjectID ?? m_ObjectID;

        private ulong GetValidDataLength(IoRequestContext context)
        {
            if (m_InstantiatedSourceAccessor == null)
            {
                // Just use the last write offset
                return m_LocalContent.GetEndOffset();
            }
            
            VolumeObjectAllInformation attributes = new();

            m_InstantiatedSourceAccessor.GetAttributes(ref attributes, context);

            // Take smaller value from explicit EOF and underlying content length, as underlying length is treated as VDL but it can be shortened by explicit EOF.
            ulong clampedSourceLength = m_ExplicitEndOfFile ? Math.Min(attributes.FileSize, m_EndOfFile) : attributes.FileSize;

            return Math.Max(clampedSourceLength, m_LocalContent.GetEndOffset());
        }

        private ulong GetEndOfFileOffset(IoRequestContext context)
        {
            if ((m_ExplicitEndOfFile == false) && (m_InstantiatedSourceAccessor != null))
            {
                VolumeObjectAllInformation attributes = new();

                m_InstantiatedSourceAccessor.GetAttributes(ref attributes, context);

                return attributes.FileSize;
            }
            else
            {
                return m_EndOfFile;
            }
        }

        private bool TryUpdateExtentsOnWrite(IoRequestContext ioRequestContext, ulong terminalWriteOffset)
        {
            if (GetEndOfFileOffset(ioRequestContext) < terminalWriteOffset)
            {
                m_EndOfFile = terminalWriteOffset;
                m_ExplicitEndOfFile = true;

                return true;
            }

            return false;
        }

        internal SystemErrorCode Read(IoRequestContext ioRequestContext, ulong readOffset, ref BufferAdapter buffer, uint length, bool updateAccessTime, out uint bytesRead)
        {
            bytesRead = 0;

            // TODO: better semantics of the IO error.
            if (m_HasIoError)
            {
                m_Layer.Volume.Logger.LogError("Local layer: file node: read failing, file '{Path}' deemed having IO error", Name);

                return SystemErrorCode.ReadFault;
            }

            // TODO: Lock file range corresponding to the read request
            // TODO: Determine whether the file can be read and what is the region with valid content
            ulong validLength;

            lock (LockObject)
            {
                validLength = GetEndOfFileOffset(ioRequestContext);
            }

            ulong currentReadOffset = readOffset;
            ulong terminalReadOffset = Math.Min(validLength, readOffset + length);

            // TODO: This assumes block-based read but it might not be "the case" at all possibly - consider options when e.g. reading from local file created by appending to existing static content, in such a case it probably does not make sense to anticipate static range of the content would need to be cached >>here<< but rather within the static file itself. At the same time when a cache block has to cover this file it should contain all information necessary to avoid back and forth between this and static with a cache block necessary in each of those.

            if (currentReadOffset >= terminalReadOffset)
            {
                // This should yield EOF instead of "all good"
                // TODO: This should be called universally, in higher-tier method perhaps?
                UpdateAccessTimes(updateAccessTime, false);

                return SystemErrorCode.HandleEOF;
            }

            while (currentReadOffset < terminalReadOffset)
            {
                ulong cacheBlockOffset = AlignToCachBlockOffset(currentReadOffset);
                SharedLockTrackingContext? cacheBlockContext = null;
                uint blockBytesRead;

#warning TODO: I need to have local content ranges defined here and determine whether the read should be done from those, from instantiation source file, or "not at all"
                try
                {
                    cacheBlockContext = m_CCM.GetCacheBlock(ioRequestContext, cacheBlockOffset, out string tag);

                    if (cacheBlockContext == null)
                    {
                        m_Layer.Volume.Logger.LogError("Local layer: file node: read failing, file '{Path}': failed to acquire cache block for '{Offset}'. Tag: {Tag}", Name, cacheBlockOffset, tag);

                        return SystemErrorCode.ReadFault;
                    }

                    // Note: The assert/assumption below is inaccurate. Cache block does not need to be fully written (consider non-instantiated file which only has specific ranges written and others omitted).
                    //uint expectedCacheBlockBytes = (uint) (Math.Min(currentCacheBlockOffset + CacheBlock.FixedSize, validLength) - currentCacheBlockOffset);

                    //Debug.Assert(expectedCacheBlockBytes == cacheBlockContext.Block!.ValidBytes);

                    // Block content is "offset+valid length"
                    ulong actualStartOffset = Math.Max(cacheBlockOffset, readOffset) - cacheBlockOffset;
                    ulong desiredReadEndOffset = Math.Min(cacheBlockOffset + CacheBlock.FixedSize, terminalReadOffset) - cacheBlockOffset;
                    ulong maximumPossibleEndOffset = Math.Min(cacheBlockOffset + (ulong)cacheBlockContext.Block.ValidBytes, terminalReadOffset) - cacheBlockOffset;
                    ulong actualReadEndOffset = Math.Max(actualStartOffset, maximumPossibleEndOffset);

#warning TODO: Fail if cache block length is not what it should be here

                    uint actualBytesToRead = (uint)(actualReadEndOffset - actualStartOffset);
                    uint desiredBytesToRead = (uint)(desiredReadEndOffset - actualStartOffset);

                    blockBytesRead = desiredBytesToRead;
                    buffer.CopyFrom(cacheBlockContext.Block.Bytes, (uint) actualStartOffset, bytesRead, actualBytesToRead);

                    if (actualBytesToRead < desiredBytesToRead)
                    {
                        // Zero the remainder of the buffer out
                        buffer.Clear(bytesRead + actualBytesToRead, desiredBytesToRead - actualBytesToRead);
                    }
                }
                finally
                {
                    cacheBlockContext?.Release(ioRequestContext);
                }

                // TODO: Migrate this to other read impls or pull this up to parent type!
                uint blockReadStart = (uint)(readOffset + bytesRead - cacheBlockOffset);
                uint expectedReadLength = (uint)Math.Min(terminalReadOffset - cacheBlockOffset, CacheBlock.FixedSize) - blockReadStart;

                if (expectedReadLength != blockBytesRead)
                {
                    m_Layer.Volume.Fail("Read IO inconsistency detected, cache block read provided unexpected amount of data");
                    m_Layer.Volume.Logger.LogError("Local layer: file node: read failing, file '{Path}': cache block read provided unexpected amount of data", Name);

                    return SystemErrorCode.ReadFault;
                }

                bytesRead += blockBytesRead;
                currentReadOffset = cacheBlockOffset + CacheBlock.FixedSize;
            }

            UpdateAccessTimes(updateAccessTime, false);

            return SystemErrorCode.Success;
        }

        private static ulong AlignToCachBlockOffset(ulong readOffset)
        {
            return ((readOffset / CacheBlock.FixedSize) * CacheBlock.FixedSize);
        }

        public bool ReadToCacheBlock(IoRequestContext ioRequestContext, CacheBlock block, ulong cacheBlockOffset)
        {
            try
            {
                return ReadToCacheBlockIntern(ioRequestContext, block, cacheBlockOffset);
            }
            catch (ArgumentOutOfRangeException error)
            {
                m_Layer.Volume.Logger.LogError("ReadToCacheBlock: failed with ex. {Error}: file '{Path}', offset {Offset}, local content {Content}", error, GetSessionPath()?.ToPureString() ?? String.Empty, cacheBlockOffset, m_LocalContent.ToString());
                m_Layer.Volume.Fail($"{nameof(ArgumentOutOfRangeException)} in {nameof(ReadToCacheBlock)}");

                throw;
            }
        }

        private bool ReadToCacheBlockIntern(IoRequestContext ioRequestContext, CacheBlock block, ulong cacheBlockOffset)
        {
            // The read may still be happening from backend content, if any - mind "local content"
            if (m_LocalContent.Intersects(new WW.VV.Core.Range(cacheBlockOffset, CacheBlock.FixedSize)))
            {
                // The content has to be local -> read from storage
                ulong vdl;

                lock (LockObject)
                {
                    vdl = GetValidDataLength(ioRequestContext);
                }

                if (cacheBlockOffset >= vdl)
                {
                    block.ValidBytes = 0;

                    return true;
                }

                if (m_Layer.Volume.Storage.TryRead(m_Layer, FileID, block.Bytes, cacheBlockOffset, CacheBlock.FixedSize, out uint bytesRead) == true)
                {
                    block.ValidBytes = bytesRead;

                    return true;
                }

                IStorageObject? storageObject = GetStorageObject(ioRequestContext);

                if (storageObject == null)
                {
                    m_Layer.Volume.Logger.LogError("ReadToCacheBlock: failed to get storage object for file '{Name}'", Name);

                    block.ValidBytes = 0;

                    return false;
                }

                // TODO: Make use of the error code
                bool ioResult = storageObject.Read(block.Bytes, cacheBlockOffset, CacheBlock.FixedSize, out bytesRead, out SystemErrorCode errorCode, m_Layer.Volume.Logger);

                block.ValidBytes = bytesRead;

                if (ioResult == false)
                {
                    m_Layer.Volume.Logger.LogError("ReadToCacheBlock: '{Name}': failed to read from storage object: '{Error}'", Name, errorCode);
                }

                return ioResult;
            }
            else if (m_InstantiatedSourceAccessor != null)
            {
                BufferAdapter buffer = new(block.Bytes);
                SystemErrorCode sourceReadResult = m_InstantiatedSourceAccessor.Read(cacheBlockOffset, ref buffer, CacheBlock.FixedSize, out uint bytesReadFromSource, ioRequestContext);

                if ((sourceReadResult != SystemErrorCode.Success) && (sourceReadResult != SystemErrorCode.HandleEOF))
                {
                    m_Layer.Volume.Logger.LogError("ReadToCacheBlock: '{Name}': unexpected IO result '{Result}'.", Name, sourceReadResult);

                    return false;
                }

                block.Offset = cacheBlockOffset;
                block.ValidBytes = bytesReadFromSource;

                return true;

            }
            else
            {
                block.ValidBytes = 0;
                Array.Clear(block.Bytes);

                return true;
            }
        }

        private bool m_HasIoError = false;

        internal SystemErrorCode Write(IoRequestContext ioRequestContext, bool append, bool constrained, ulong fileOffset, ref BufferAdapter buffer, uint length, bool updateAccessTime, bool updateWriteTime, out uint bytesWritten)
        {
            // m_Layer.Volume.Logger.LogInformation("Write: {FileID}:{Off}+{Length}", FileID, fileOffset, length);

            // TODO: Note that the code below is naive and does not handle written ranges & existing underlying content sources in any way.
            bytesWritten = 0;

            if (m_Layer.Volume.BlockStore.HasCapacityAvailable(ioRequestContext) == false)
            {
                return SystemErrorCode.DiskFull;
            }

            // TODO: Lock file range corresponding to the read request
            // TODO: Determine whether the file can be read and what is the region with valid content
            ulong validLength, endOfFileOffset;
            ulong effectiveFileOffset;
            bool localContentUpdated = false;

            lock (LockObject)
            {
                validLength = GetValidDataLength(ioRequestContext);
                endOfFileOffset = GetEndOfFileOffset(ioRequestContext);
                effectiveFileOffset = append ? validLength : fileOffset;
            }

            ulong currentWriteOffset = effectiveFileOffset;
            ulong terminalWriteOffset = effectiveFileOffset + length;

            if (constrained)
            {
                terminalWriteOffset = Math.Min(terminalWriteOffset, endOfFileOffset);
            }

            ulong currentCacheBlockOffset = AlignToCachBlockOffset(currentWriteOffset);

            // TODO: This assumes block-based read but it might not be "the case" at all possibly - consider options when e.g. reading from local file created by appending to existing static content, in such a case it probably does not make sense to anticipate static range of the content would need to be cached >>here<< but rather within the static file itself. At the same time when a cache block has to cover this file it should contain all information necessary to avoid back and forth between this and static with a cache block necessary in each of those.

            while (currentCacheBlockOffset < terminalWriteOffset)
            {
                SharedLockTrackingContext? cacheBlockContext = null;
                uint blockBytesWritten;

                try
                {
                    cacheBlockContext = m_CCM.GetCacheBlock(ioRequestContext, currentCacheBlockOffset, out string tag);

                    if (cacheBlockContext == null)
                    {
                        m_Layer.Volume.Logger.LogError("Failed to get cache block while writing file {Name} at offset {Offset}. Current length: {Length}. Tag: {Tag}", Name, currentCacheBlockOffset, m_EndOfFile, tag);
                        m_Layer.Volume.Fail($"Failed to get cache block while writing file {Name} at offset {currentCacheBlockOffset}. Current length: {m_EndOfFile}. Tag: {tag}");

                        return SystemErrorCode.WriteFault;
                    }

                    // Block content is "offset+valid length"
                    uint actualStartOffset = (uint)(Math.Max(currentCacheBlockOffset, effectiveFileOffset) - currentCacheBlockOffset);
                    ulong maximumPossibleEndOffset = Math.Min(currentCacheBlockOffset + CacheBlock.FixedSize, terminalWriteOffset) - currentCacheBlockOffset;
                    ulong actualEndOffset = Math.Max(actualStartOffset, maximumPossibleEndOffset);

                    blockBytesWritten = (uint)(actualEndOffset - actualStartOffset);

                    if (cacheBlockContext.Block.SynchronizeToFrame(ioRequestContext) == false)
                    {
                        m_Layer.Volume.Logger.LogError("Failed to synchronize cache block while writing file {Name} at offset {Offset}. Current length: {Length}. Tag: {Tag}", Name, currentCacheBlockOffset, m_EndOfFile, tag);
                        m_Layer.Volume.Fail($"Failed to synchronize cache block while writing file {Name} at offset {currentCacheBlockOffset}. Current length: {m_EndOfFile}. Tag: {tag}");

                        return SystemErrorCode.WriteFault;
                    }

                    // Nicer...
                    uint blockBytesToConsider = cacheBlockContext.Block.ValidBytes;

                    if (currentCacheBlockOffset + cacheBlockContext.Block.ValidBytes > validLength)
                    {
                        // This should only be possible if file was trimmed to certain size and I'm reading from underlying content source which is longer
                        blockBytesToConsider = (uint) (currentCacheBlockOffset > validLength ? 0 : Math.Min(cacheBlockContext.Block.ValidBytes, validLength - currentCacheBlockOffset));
                    }
                    // ...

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
                            m_Layer.Volume.Logger.LogError("Failed to register cache block for serialization while writing file {Name} at offset {Offset}. Current length: {Length}. Tag: {Tag}", Name, currentCacheBlockOffset, m_EndOfFile, tag);
                            m_Layer.Volume.Fail($"Failed to register cache block for serialization while writing file {Name} at offset {currentCacheBlockOffset}. Current length: {m_EndOfFile}. Tag: {tag}");

                            return SystemErrorCode.WriteFault;
                        }

                        ioRequestContext.Cache.TmpNotifyWrite(cacheBlockContext.Block);

                        localContentUpdated = true;
                    }
                    else
                    {
                        m_Layer.Volume.Logger.LogTrace("While writing file {Name} at {Offset}+{Length}: block write skipped as no write was necessary", Name, currentCacheBlockOffset, actualStartOffset);
                    }

                    m_LocalContent.Insert(new WW.VV.Core.Range(currentCacheBlockOffset, cacheBlockContext.Block.ValidBytes));
                }
                finally
                {
                    cacheBlockContext?.Release(ioRequestContext);
                }

                bytesWritten += blockBytesWritten;
                currentCacheBlockOffset += CacheBlock.FixedSize;
            }

            bool sizeUpdated = false;

            lock (LockObject)
            {
                sizeUpdated = TryUpdateExtentsOnWrite(ioRequestContext, terminalWriteOffset);
            }

            if (sizeUpdated || localContentUpdated || updateAccessTime || updateWriteTime)
            {
                RegisterForSerialization(ioRequestContext);
            }

            UpdateAccessTimes(updateAccessTime, updateWriteTime);

            return SystemErrorCode.Success;
        }

        private void UpdateAccessTimes(bool updateAccessTime, bool updateWriteTime)
        {
            if (updateAccessTime || updateWriteTime)
            {
                DateTime now = DateTime.UtcNow;

                lock (LockObject)
                {
                    if (updateAccessTime)
                    {
                        m_LastAccessTime = now;
                    }

                    if (updateWriteTime)
                    {
                        m_LastWriteTime = now;
                    }
                }
            }
        }

        // private readonly object m_LockObject = new();
        // This is known to be "not safe", but I should never be exposing these objects (even as interfaces, right?) outside.
        private object LockObject => this;

        internal void ConfigureInstantiationSource(IoRequestContext context, IVolumeObjectAccessor childAccessor)
        {
            // TODO: Should I keep a handle to the child here?
            m_InstantiatedSourceAccessor = new RuntimeFileInstantiationSource(this, childAccessor, childAccessor.Layer);

            m_HasExplicitAttributes = false;

#warning TODO: Interpret the exit code!
            SystemErrorCode result = childAccessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, context);

            if (result == SystemErrorCode.Success)
            {
                m_CreationTime = creationTime;
                m_LastAccessTime = lastAccessTime;
                m_LastWriteTime = lastWriteTime;
            }

            // TODO: Make sure this one gets released when the file gets deleted
            // TODO: "this" needs to be notified when target changes/is removed/...
        }

        private RuntimeFileInstantiationSource? m_InstantiatedSourceAccessor;

        protected override void FillAttributesInternal(IoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            base.FillAttributesInternal(ioRequestContext, ref attributes);

#warning todo interpret exit code
            var result = GetAttributes(ioRequestContext, out FileAttributes fileAttributes);

            attributes.Attributes = (uint)((fileAttributes == 0) ? FileAttributes.Normal : fileAttributes);
            attributes.FileSize = GetEndOfFileOffset(ioRequestContext);
            attributes.AllocationSize = (attributes.FileSize + 4095) & (~((ulong)4095));
            attributes.SecurityAttributes = m_SecurityAttributes;

            if (m_InstantiatedSourceAccessor != null)
            {
                VolumeObjectAllInformation info = new();

                // TODO Error code!
                m_InstantiatedSourceAccessor.GetAttributes(ref info, ioRequestContext);
                attributes.Id = info.Id;

                if (m_HasExplicitAttributes == false)
                {
#warning I should be using base attributes here as well?

                    attributes.SecurityAttributes = info.SecurityAttributes;
                }
            }
        }

        internal override SystemErrorCode GetAttributes(IoRequestContext context, out FileAttributes attributes)
        {
            return GetAttributes2(context, out attributes);
        }

        internal SystemErrorCode SetAttributes(IoRequestContext ioRequest, FileAttributes attributes, SecurityAttributes? securityAttributes)
        {
            if (attributes != FileAttributes.Normal)
            {
                m_FileAttributes = (uint)attributes & ~(uint)FileAttributes.Normal;
            }
            else
            {
                m_FileAttributes = 0;

                if (securityAttributes.HasValue && ((securityAttributes.Value.TraditionalPermissions & PosixPermissions.AllWrite) == 0))
                {
                    m_FileAttributes = (uint) FileAttributes.ReadOnly;
                }
            }

            if (securityAttributes.HasValue && ((securityAttributes.Value.TraditionalPermissions & PosixPermissions.Valid) != 0))
            {
                m_SecurityAttributes.TraditionalPermissions = securityAttributes.Value.TraditionalPermissions;
            }
            else
            {
                // TODO: I may need to rethink the "is valid", should be sort of pointless as both sets should be valid?
                if (m_SecurityAttributes.TraditionalPermissions == 0)
                {
                    m_SecurityAttributes.TraditionalPermissions = PosixPermissions.AllAccess | PosixPermissions.Valid;
                }

                if ((attributes & FileAttributes.ReadOnly) != 0)
                {
                    m_SecurityAttributes.TraditionalPermissions &= ~PosixPermissions.AllWrite;
                }
            }

            if (securityAttributes.HasValue && securityAttributes.Value.UserID != SecurityAttributes.InvalidID && securityAttributes.Value.UserID != SecurityAttributes.InvalidID)
            {
                m_SecurityAttributes.UserID = securityAttributes.Value.UserID;
            }

            if (securityAttributes.HasValue && securityAttributes.Value.GroupID != SecurityAttributes.InvalidID && securityAttributes.Value.GroupID != SecurityAttributes.InvalidID)
            {
                m_SecurityAttributes.GroupID = securityAttributes.Value.GroupID;
            }

            m_HasExplicitAttributes = true;

            RegisterForSerialization(ioRequest);

            return SystemErrorCode.Success;
        }
        internal SystemErrorCode SetAllocationSize(IoRequestContext ioRequest, ulong offset)
        {
            // TODO: Interpret the hint somehow? To storage perhaps?
            // TODO: I'm misintepreting here

            ulong fileSize = GetEndOfFileOffset(ioRequest);

            m_Layer.Volume.Logger.LogTrace("SetAllocationSize: {Name} ({ID}): offset = {Offset}, current size = {FileSize}", GetSessionPath()?.ToPureString(), FileID, offset, fileSize);

            if (fileSize >= offset)
            {
                // Trim, current end of file is beyond the offset given.
                return SetEndOfFile(ioRequest, offset);
            }
            else
            {
                // It's just the alloc size, don't extend.
                return SystemErrorCode.Success;
            }
        }

        internal SystemErrorCode SetEndOfFile(IoRequestContext ioRequestContext, ulong offset)
        {
            // TODO tRUNCATION INVOCATION?
            // TODO: Verify (somewhere) handle has the access - on handle level already?
            //lock (something)
            
            m_Layer.Volume.Logger.LogTrace("SetEndOfFile: {Name} ({ID}): offset = {Offset} (current size: {Size})", GetSessionPath()?.ToPureString(), FileID, offset, GetEndOfFileOffset(ioRequestContext));

            GetAttributes(ioRequestContext, out FileAttributes attributes);

            if ((attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly)
            {
                m_Layer.Volume.Logger.LogTrace("SetEndOfFile: {Name} ({ID}): read-only, failing", GetSessionPath()?.ToPureString(), FileID);

                return SystemErrorCode.AccessDenied;
            }

            m_Layer.Volume.Logger.LogTrace("SetEndOfFile: {Name} ({ID}): current EOF: {Offset} ({Explicit})", GetSessionPath()?.ToPureString(), FileID, m_EndOfFile, m_ExplicitEndOfFile);

            lock (LockObject)
            {
                m_EndOfFile = offset;
                m_ExplicitEndOfFile = true;
            }

            this.Layer.Volume.Logger.LogTrace("File node: trimming local ranges of {Target} ({ID}) to {Offset}", GetSessionPath()?.ToPureString(), FileID, offset);

            // No matter the setting mode (EOF or allocation) actual local data _cannot_ be longer -> trim.
            m_LocalContent.Trim(offset);

            RegisterForSerialization(ioRequestContext);

            // TODO: I should own IO lock range here - for the whole file here, perhaps. Or not really - just for the range beyond the offset I'm trimming to

            // TODO: Error level
            m_CCM.TrimCachedContent(ioRequestContext, offset);

            if (offset == 0)
            {
                lock (LockObject)
                {
                    if (m_InstantiatedSourceAccessor != null)
                    {
                        // Trim requires write lock so this is safe?
                        m_InstantiatedSourceAccessor.Release(ioRequestContext);
                        m_InstantiatedSourceAccessor = null;
                    }
                }
            }

            return SystemErrorCode.Success;
        }

        // TODO: Unify with directory
        private uint m_FileAttributes = 0;
        private bool m_HasExplicitAttributes;

        protected SystemErrorCode GetAttributes2(IoRequestContext context, out FileAttributes attributes)
        {
            if ((m_InstantiatedSourceAccessor != null) && (m_HasExplicitAttributes == false))
            {
                return m_InstantiatedSourceAccessor.GetAttributes(context, out attributes);
            }

            attributes = (FileAttributes)m_FileAttributes;

            return SystemErrorCode.Success;
        }

        //protected SystemErrorCode GetSecurityAttributes2(IoRequestContext context, out SecurityAttributes attributes)
        //{
        //    if ((m_InstantiatedSourceAccessor != null) && (m_HasExplicitAttributes == false))
        //    {
        //        return m_InstantiatedSourceAccessor.GetSecurityAttributes(context, out attributes);
        //    }

        //    attributes = m_SecurityAttributes;

        //    return SystemErrorCode.Success;
        //}

        internal override VolumeObjectEnumInfo GetEnumInfo(IoRequestContext context)
        {
#warning todo interpret exit code
            var result = GetAttributes(context, out FileAttributes fileAttributes);

            SecurityAttributes? sa = null;
            ulong objectId = m_ObjectID;

            if (m_InstantiatedSourceAccessor != null)
            {
                if (m_HasExplicitAttributes == false)
                {
                    result = m_InstantiatedSourceAccessor.GetSecurityAttributes(context, out SecurityAttributes baseSa);

                    if (result != SystemErrorCode.Success)
                    {
                        // return result;
                    }

                    sa = baseSa;
                }

                VolumeObjectAllInformation info = new();

                // TODO Error code!
                m_InstantiatedSourceAccessor.GetAttributes(ref info, context);
                objectId = info.Id;
            }

            return new VolumeObjectEnumInfo()
            {
#warning TODO type
                Attributes = (uint)fileAttributes,
                Size = GetEndOfFileOffset(context),
                Name = Name.Original.Name,
                CreationTime = m_CreationTime,
                LastAccessTime = m_LastAccessTime,
                LastWriteTime = m_LastWriteTime,
                IsDeleted = IsDeleted,
                DbgObject = this,
                SecurityAttributes = sa ?? m_SecurityAttributes,
                Id = objectId,
                Object = this
            };
        }

        internal SystemErrorCode Move(IoRequestContext ioRequestContext, HandleWrapper accessor, CanonicObjectPath targetPath, bool replaceIfExists)
        {
            if (m_Layer.Volume.BlockStore.HasCapacityAvailable(ioRequestContext) == false)
            {
                return SystemErrorCode.DiskFull;
            }

            // The move requires write lock on common ancestor of both start and target location -> I need to go from above
            return m_Layer.Volume.MoveFile(ioRequestContext, m_Layer, accessor, targetPath, replaceIfExists);
        }

        internal SystemErrorCode MoveToNewEntry(IoRequestContext ioRequestContext, IVolumeObjectAccessor targetParentAccessor, CanonicObjectPathElement targetPathPivot)
        {
            if (targetParentAccessor is not HandleWrapper localHandle)
            {
                // TODO: This is logical error, caller should ensure this is local
                m_Layer.Volume.Logger.LogCritical("Unexpected: target accessor for a move is non-local");

                return SystemErrorCode.InvalidFunction;
            }

            if (localHandle.m_Owner is not DirectoryNode targetParent)
            {
                // TODO: This is logical error, caller should ensure this is local
                m_Layer.Volume.Logger.LogCritical("Unexpected: target accessor for a move is not a directory");

                return SystemErrorCode.InvalidFunction;
            }

            // Target entry does not exist, I just have its path
            VOAQueryResult res1 = new();
            IVolumeObjectAccessor? sourceOtherAccessor = m_Layer.Volume.GetVolumeObjectAccessor(ioRequestContext, GetSessionPath(), VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res1);

            bool hasExistingSourceOnLowerLayer = (sourceOtherAccessor != null);

            sourceOtherAccessor?.Release(ioRequestContext);

            // Add the entry to the target parent dir
            CanonicObjectName name = targetPathPivot.GetSubPath(targetPathPivot.Depth - 1).Content.Clone();

            // Note that the entry _can_ exist as deleted
            bool added = targetParent.AddChildOnMove(ioRequestContext, this, name);

            if (added == false)
            {
                m_Layer.Volume.Logger.LogCritical("Unexpected: failed to add child during move");

                return SystemErrorCode.AccessDenied;
            }

            // Create stub in current parent if necessary (if it's overriding existing lower level entry)
            m_Parent.RemoveChildFileOnMove(this, hasExistingSourceOnLowerLayer);

            // Rename & change parent here
            Name = name;
            m_Parent = targetParent;

            RegisterForSerialization(ioRequestContext);

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode ReplaceExistingEntry(IoRequestContext ioRequestContext, IVolumeObjectAccessor targetAccessor)
        {
            if (targetAccessor is not HandleWrapper localHandle)
            {
                m_Layer.Volume.Logger.LogCritical("Unexpected: target accessor for a move is non-local");

                // TODO: This is logical error, caller should ensure this is local
                return SystemErrorCode.InvalidFunction;
            }

            // Check whether the source needs to be marked as deleted
            VOAQueryResult res1 = new();
            IVolumeObjectAccessor? sourceOtherAccessor = m_Layer.Volume.GetVolumeObjectAccessor(ioRequestContext, GetSessionPath(), VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res1);

            bool hasExistingSourceOnLowerLayer = (sourceOtherAccessor != null);

            sourceOtherAccessor?.Release(ioRequestContext);

            DirectoryNode targetParent = localHandle.m_Owner.Parent;
            CanonicObjectName targetName = targetAccessor.Name.Clone();

            // Delete it - no handles and I own write lock on ancestor
            var retVal = targetAccessor.SetDeleteFileInformation(true, ioRequestContext);

            if (retVal != SystemErrorCode.Success)
            {
                return retVal;
            }

            // Allow hiding existing local entry as it is expected it still is around
            bool added = targetParent.AddChildOnMove(ioRequestContext, this, targetName, hideExisting: true);

            if (added == false)
            {
                m_Layer.Volume.Logger.LogCritical("Unexpected: failed to add child during move");

                return SystemErrorCode.AccessDenied;
            }

            // Create stub in current parent if necessary (if it's overriding existing lower level entry)
            m_Parent.RemoveChildFileOnMove(this, hasExistingSourceOnLowerLayer);

            // Rename & change parent here
            Name = targetName;
            m_Parent = targetParent;

            RegisterForSerialization(ioRequestContext);

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode SetDeleteFileInformation(IoRequestContext ioRequestContext, bool setDeleteFlag)
        {
            // TODO: Some sort of a lock? Not necessary but attributes/stuff written in different threads needs to be volatile
            var result = GetAttributes(ioRequestContext, out FileAttributes attributes);

            if (result != SystemErrorCode.Success)
            {
                return result;
            }

            // TODO: Should this happen if I'm not deleting actually?
            if (attributes.HasFlag(FileAttributes.ReadOnly))
            {
                return SystemErrorCode.AccessDenied;
            }

#warning TODO Lock
            MarkedForDeletionOnClose = setDeleteFlag;

            return SystemErrorCode.Success;
        }
        protected override void OnLastHandleCleanedUp(IoRequestContext ioRequestContext)
        {
            if (HasDeletePending)
            {
#warning TODO: This may fail if there's concurrent "handle creation" till delete gets resolved - should be "TryDelete" and support failure!!!
                if (MarkedAsReplaced == false)
                {
                    m_Layer.Volume.DeleteFile(ioRequestContext, m_Layer, this.GetSessionPath());
                }
            }
        }

        protected override void OnLastHandleReleased(IoRequestContext ioRequestContext)
        {
//            if (HasDeletePending)
//            {
//#warning TODO: This may fail if there's concurrent "handle creation" till delete gets resolved - should be "TryDelete" and support failure!!!
//                m_Layer.Volume.DeleteFile(ioRequestContext, m_Layer, this.GetSessionPath());
//            }
        }
        internal override void CommitDeletion(IoRequestContext ioRequestContext)
        {
            MarkedForDeletionOnClose = false;

            if (m_InstantiatedSourceAccessor != null)
            {
                m_InstantiatedSourceAccessor.Release(ioRequestContext);
                m_InstantiatedSourceAccessor = null;
            }

            base.CommitDeletion(ioRequestContext);

            m_LocalContent.Clear();
            m_EndOfFile = 0;
            m_ExplicitEndOfFile = true;

            this.Layer.Volume.Logger.LogTrace("File node: reset local ranges: {Target} ({ID})", GetSessionPath()?.ToPureString(), FileID);
        }

        internal SystemErrorCode SetTimes(IoRequestContext context, DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime)
        {
            // TODO: Deny if access rights insufficient?


            if (creationTime != DateTime.MinValue)
            {
                m_CreationTime = creationTime.ToUniversalTime();
            }

            if (lastAccessTime != DateTime.MinValue)
            {
                m_LastAccessTime = lastAccessTime.ToUniversalTime();
            }

            if (lastWriteTime != DateTime.MinValue)
            {
                m_LastWriteTime = lastWriteTime.ToUniversalTime();
            }

            RegisterForSerialization(context);

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            // TODO: Deny if access rights insufficient?

            creationTime = m_CreationTime;
            lastAccessTime = m_LastAccessTime;
            lastWriteTime = m_LastWriteTime;

            return SystemErrorCode.Success;
        }

        internal override WriteLayerObjectDescriptor GetDbgDescriptor()
        {
            return new WriteLayerFileDescriptor()
            {
                Name = Name.Original.Name,
                Length = m_EndOfFile,
                Attributes = m_FileAttributes,
                HasExplicitAttributes = m_HasExplicitAttributes
            };
        }

        internal override bool Flush(IoRequestContext ioRequestContext)
        {
            bool result = m_CCM.AbandonAllCacheBlocks(ioRequestContext);

            result &= base.Flush(ioRequestContext);

            return result;
        }

        internal override void ReleaseInterLayerLinks(IoRequestContext ioRequestContext)
        {
            if (m_InstantiatedSourceAccessor != null)
            {
                m_InstantiatedSourceAccessor.Release(ioRequestContext);
                m_InstantiatedSourceAccessor = null;
            }

            base.ReleaseInterLayerLinks(ioRequestContext);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
            }

            base.Dispose(disposing);
        }

        private IStorageObject? m_StorageObject;
        private bool m_StorageObjectLoadPending;

        private IStorageObject? GetStorageObject(IoRequestContext ioRequestContext)
        {
            while (true)
            {
                bool doFetch = false;

                lock (m_DbgLock)
                {
                    if (m_IsDeletedObject)
                    {
                        Debug.Assert(false);

                        return null;
                    }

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
                    var storageObject = m_Layer.Volume.BlockStore.GetStorageObject(ioRequestContext, m_ObjectID);

                    lock (m_DbgLock)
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
        public ulong FileID => m_ObjectID;

        public FileDescriptor GetDescriptor()
        {
            FileDescriptor descriptor = new();

            // TODO: Locking
            lock (m_DbgLock)
            {
                descriptor.FileID = FileID;
                descriptor.Deleted = m_IsDeletedObject;
                descriptor.Attributes = m_FileAttributes;
                descriptor.HasExplicitAttributes = m_HasExplicitAttributes;
                descriptor.CreationTime = m_CreationTime;
                descriptor.LastWriteTime = m_LastWriteTime;
                descriptor.LastAccessTime = m_LastAccessTime;
                descriptor.ValidDataLength = this.m_EndOfFile;
                descriptor.ExplicitValidDataLength = m_ExplicitEndOfFile;
                descriptor.Name = this.Name.Original.Name;
                descriptor.LocalContent = m_LocalContent.GetDescriptor();
                descriptor.SourceObject = m_InstantiatedSourceAccessor?.GetDescriptor();
                descriptor.Security = m_SecurityAttributes.ToDescriptor();
                descriptor.EAs = m_ExtendedAttributes?.Select(ea => ea.Value.GetDescriptor()).ToArray();
            }

            return descriptor;
        }
        public void InitializeFromDescriptor(IoRequestContext context, FileDescriptor descriptor)
        {
            lock (m_DbgLock)
            {
                m_ObjectID = descriptor.FileID;
                m_IsDeletedObject = descriptor.Deleted;
                m_FileAttributes = descriptor.Attributes;
                m_HasExplicitAttributes = descriptor.HasExplicitAttributes;
                m_CreationTime = descriptor.CreationTime;
                m_LastWriteTime = descriptor.LastWriteTime;
                m_LastAccessTime = descriptor.LastAccessTime;
                m_EndOfFile = descriptor.ValidDataLength;
                m_ExplicitEndOfFile = descriptor.ExplicitValidDataLength;

                m_LocalContent = RangeSet.LoadFromDescriptor(descriptor.LocalContent);
                m_SecurityAttributes = SecurityAttributesExtensions.LoadFromDescriptor(descriptor.Security);

                if (descriptor.SourceObject != null)
                {
                    IEnumerable<LayerBase> layers = Layer.Volume.GetLayers().Where(l => l.Name == descriptor.SourceObject.LayerName);

                    if (layers.Any() == false)
                    {
                        m_Layer.Volume.Logger.LogError("Unable to restore derived file link for '{Name}', source layer not found ({Layer})", this.Name, descriptor.SourceObject.LayerName);
                    }
                    else
                    {
                        if (layers.Count() > 1)
                        {
                            m_Layer.Volume.Logger.LogError("Multiple layers with the same name {Name} found, unable to restore derived file link for '{Name}' reliably", this.Name, descriptor.SourceObject.LayerName);
                        }

                        LayerBase layer = layers.First();
                        CanonicObjectPath path = CanonicObjectPath.CreatePath(Layer.Volume.ObjectNameProvider, descriptor.SourceObject.Path, context.CanonicObjectNameCache)!;
                        VOAQueryResult res1 = new();
                        IVolumeObjectAccessor? childAccessor = m_Layer.Volume.GetVolumeObjectAccessor(context, path, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res1);

                        if (layer == childAccessor?.Layer)
                        {
                            m_InstantiatedSourceAccessor = new RuntimeFileInstantiationSource(this, childAccessor, layer);
                        }
                        else
                        {
                            childAccessor?.Release(context);

                            m_Layer.Volume.Logger.LogError("Unable to restore derived file link for '{Name}' ({Path}), source layer mismatched: descriptor specifies layer '{Layer}', name lookup found '{MatchedName}' ({MatchedOrder}), but accessor for the path was found on layer '{FoundName}' ({FoundOrder})", Name, GetSessionPath(), descriptor.SourceObject.LayerName, layer.Name, layer.Order, childAccessor?.Layer.Name, childAccessor?.Layer.Order);
                        }
                    }
                }

                // Deserialize EAs
                DeserializeEAs(context, descriptor.EAs);
            }
        }

        public ISerializableObject MasterSerializable => this;
        public bool IsDeletedObject => m_IsDeletedObject;

        protected override void OnHandleCreated(IoRequestContext context, HandleWrapper newHandle, VoCreationDispositionX disposition)
        {
            base.OnHandleCreated(context, newHandle, disposition);

            // Trim the file if supposed to
            if ((disposition == VoCreationDispositionX.CreateAlways) || (disposition == VoCreationDispositionX.TruncateExisting))
            {
                SetEndOfFile(context, 0);
            }
        }

        internal bool TryCommitDissolve(IoRequestContext ioRequestContext)
        {
            return (HandleCount == 1);
        }
    }

#warning TODO: Where should this live? In common I assume?
    public interface IFileInstantiationSource
    {
        void GetAttributes(ref VolumeObjectAllInformation attributes, IoRequestContext context);
        SystemErrorCode GetAttributes(IoRequestContext context, out FileAttributes attributes);
        SystemErrorCode GetSecurityAttributes(IoRequestContext context, out SecurityAttributes attributes);
        RuntimeFileInstantiationSourceDescriptor GetDescriptor();
        SystemErrorCode Read(ulong cacheBlockOffset, ref BufferAdapter bytes, uint fixedSize, out uint bytesReadFromSource, IoRequestContext ioRequestContext);
        void Release(IoRequestContext ioRequestContext);
    }

    class RuntimeFileInstantiationSource : IFileInstantiationSource
    {
        public RuntimeFileInstantiationSource(FileNode owner, IVolumeObjectAccessor accessor, ILayerBase targetLayer)
        {
            m_Owner = owner;
            m_childAccessor = accessor;
            m_TargetLayer = targetLayer;
        }

        public IVolumeObjectAccessor m_childAccessor;
        public ILayerBase m_TargetLayer;

        public FileNode m_Owner;

        public ulong ObjectID => m_childAccessor.ObjectID;

        public void GetAttributes(ref VolumeObjectAllInformation attributes, IoRequestContext context)
        {
#warning do not ignore the exit code
            m_childAccessor.GetAttributes(ref attributes, context);
        }

        public SystemErrorCode GetAttributes(IoRequestContext context, out FileAttributes attributes)
        {
            return m_childAccessor.GetAttributes(context, out attributes);
        }

        public SystemErrorCode GetSecurityAttributes(IoRequestContext context, out SecurityAttributes attributes)
        {
            return m_childAccessor.GetSecurityAttributes(context, out attributes);
        }

        public RuntimeFileInstantiationSourceDescriptor GetDescriptor()
        {
            return new RuntimeFileInstantiationSourceDescriptor()
            {
                LayerName = m_TargetLayer.Name,
                Path = m_childAccessor.Path.ToPureString()
            };
        }

        public SystemErrorCode Read(ulong cacheBlockOffset, ref BufferAdapter bytes, uint fixedSize, out uint bytesReadFromSource, IoRequestContext ioRequestContext)
        {
            return m_childAccessor.Read(cacheBlockOffset, ref bytes, fixedSize, out bytesReadFromSource, ioRequestContext);
        }

        public void Release(IoRequestContext ioRequestContext)
        {
            m_childAccessor?.Release(ioRequestContext);
            m_childAccessor = null;
        }
    }
    public class FileInstantiationSourceDescriptorBase
    {

    }
    public class RuntimeFileInstantiationSourceDescriptor : FileInstantiationSourceDescriptorBase
    {
        public string LayerName { get; set; }
        public string Path { get; set; }
    }
}
