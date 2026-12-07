using Microsoft.Extensions.Logging;

using System.Diagnostics;

using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.Static
{
    internal class FileNode : ChildNode, ICacheBlockOwner
    {
        private FileCfgNode m_Cfg;

        public sealed override uint ObjectID => m_Cfg.ID;

        public FileNode(Layer layer, DirectoryNode parent, CanonicObjectName name, FileCfgNode cfg) :
            base(layer, parent, name)
        {
            m_Cfg = cfg;
            m_IsDeletedObject = m_Cfg.IsDeleted;

            ValidateConfiguration();
        }

        private void ValidateConfiguration()
        {
            if (m_Cfg.ContentType == FileContentType.External)
            {
                if (m_Cfg.ExternalContentPath == null)
                {
                    throw new InvalidDataException($"{nameof(m_Cfg.ExternalContentPath)}");
                }
            }
        }

        private ulong FileSize
        {
            get
            {
                return m_Cfg.ContentType switch
                {
                    FileContentType.External => (ulong)(new FileInfo(m_Cfg.ExternalContentPath!)).Length,
                    _ => 0,
                };
            }
        }

        internal SystemErrorCode Read(IoRequestContext ioRequestContext, ulong readOffset, ref BufferAdapter buffer, uint length, out uint bytesRead)
        {
            bytesRead = 0;

            // Cache time!
            // Here I expect to have underlying resource ready - some of it may be cached already, some may be "in progress"
            ulong cacheBlockOffset = ((readOffset / CacheBlock.FixedSize) * CacheBlock.FixedSize);
            ulong terminalReadOffset = Math.Min(readOffset + length, FileSize);
            bool readingToEnd = (terminalReadOffset == FileSize);

            // TODO: terminal offset needs to be derived from actual content length!!

            while (cacheBlockOffset < terminalReadOffset)
            {
                if (ProcessSingleBlock(ioRequestContext, cacheBlockOffset, readOffset, ref buffer, bytesRead, length, out uint blockBytesRead) == false)
                {
                    return SystemErrorCode.ReadFault;
                }

                // TODO: Migrate this to other read impls or pull this up to parent type!
                uint blockReadStart = (uint)(readOffset + bytesRead - cacheBlockOffset);
                uint expectedReadLength = (uint)Math.Min(terminalReadOffset - cacheBlockOffset, CacheBlock.FixedSize) - blockReadStart;

                if (expectedReadLength != blockBytesRead)
                {
                    m_Layer.Volume.Fail("Read IO inconsistency detected, cache block read provided unexpected amount of data");

                    return SystemErrorCode.ReadFault;
                }

                bytesRead += blockBytesRead;
                cacheBlockOffset += CacheBlock.FixedSize;
            }

            if (readingToEnd && bytesRead == 0)
            {
                return SystemErrorCode.HandleEOF;
            }

            return SystemErrorCode.Success;
        }

        private bool ProcessSingleBlock(IoRequestContext ioRequestContext, ulong cacheBlockOffset, ulong readOffset, ref BufferAdapter buffer, uint bytesReadAlready, uint length, out uint blockBytesRead)
        {
            SharedLockTrackingContext? cacheBlockContext = null;

            try
            {
                cacheBlockContext = GetCacheBlock(ioRequestContext, cacheBlockOffset);

                return ReadFromBlock(cacheBlockContext, cacheBlockOffset, ioRequestContext, readOffset, ref buffer, bytesReadAlready, length, out blockBytesRead);
            }
            finally
            {
                cacheBlockContext?.Release(ioRequestContext);
            }
        }

        private static bool ReadFromBlock(SharedLockTrackingContext loadedCacheBlock, ulong cacheBlockOffset, IoRequestContext ioRequestContext, ulong readOffset, ref BufferAdapter buffer, uint bytesReadAlready, uint length, out uint blockBytesRead)
        {
            // Block content is "offset+valid length"
            ulong actualStartOffset = Math.Max(cacheBlockOffset, readOffset) - cacheBlockOffset;
            ulong maximumPossibleEndOffset = Math.Min(cacheBlockOffset + (ulong)loadedCacheBlock.Block.ValidBytes, readOffset + length) - cacheBlockOffset;
            ulong actualEndOffset = Math.Max(actualStartOffset, maximumPossibleEndOffset);

            blockBytesRead = (uint)(actualEndOffset - actualStartOffset);
            buffer.CopyFrom(loadedCacheBlock.Block.Bytes, (uint) actualStartOffset, bytesReadAlready, blockBytesRead);

            return true;
        }

        private SharedLockTrackingContext GetCacheBlock(IoRequestContext ioRequestContext, ulong cacheBlockOffset)
        {
            // "Read this from cache", and it may take multiple tries since a cache block might be blocked by pending unload
            CacheBlock? loadedCacheBlock = null;
            CacheBlockWaitToken? pendingBlockToken = null;
            CacheBlockLoadContext? loadContext = null;

            try
            {
                while (true)
                {
                    bool cacheBlockAcquired = false;//, performBlockLoad = false;

                    lock (m_LockObject)
                    {
                        if (m_LoadedCacheBlocks.TryGetValue(cacheBlockOffset, out loadedCacheBlock) == false)
                        {
                            if (m_PendingCacheBlockLoads.TryGetValue(cacheBlockOffset, out loadContext))
                            {
                                // Load is pending
                                pendingBlockToken = loadContext.RegisterForReadLock(ioRequestContext);
                            }
                            else
                            {
                                // Not pending yet -> go for it
                                loadContext = ioRequestContext.AcquireCacheBlockLoadContext();
                                m_PendingCacheBlockLoads[cacheBlockOffset] = loadContext;
                                //performBlockLoad = true;
                            }

                            break;
                        }

                        cacheBlockAcquired = loadedCacheBlock.TryAcquireReadLock();
                    }

                    // Cache block found
                    if (cacheBlockAcquired)
                    {
                        // Block is locked -> go ahead and read it
                        return SharedLockTrackingContext.AcquireAndBind(ioRequestContext, loadedCacheBlock);
                    }

                    // Block is available but could not be locked -> release pending, retry
                    Thread.Yield();
                }

                if (pendingBlockToken != null)
                {
                    return WaitForPendingLoad(pendingBlockToken);
                }
            }
            finally
            {
                if (pendingBlockToken != null)
                {
                    ioRequestContext.ReleaseCacheBlockWaitToken(pendingBlockToken);
                    pendingBlockToken = null;
                }
            }

            // I am responsible for actual load -> fetch the cache block and then do actual IO 
            bool readResult;
            CacheBlock? block = ioRequestContext.Cache.TryGetFreeBlock(ioRequestContext);

            if (block == null)
            {
                m_Layer.Volume.Logger.LogError("GetCacheBlock: ReadToCacheBlock failed");

                readResult = false;
            }
            else
            {
                readResult = ReadToCacheBlock(block, cacheBlockOffset);

                if (readResult == false)
                {
                    // Load failed, fail the op
                    ioRequestContext.Cache.RegisterUnusedBlock(block);
                }
                else
                {
                    // Block is loaded
                    bool lockAcquired = block.TryAcquireReadLock();

                    Debug.Assert(lockAcquired);

                    block.BindOwner(this, BlockFlushMode.None);
                    block.Offset = cacheBlockOffset;

                    loadContext.Bind(ioRequestContext, block);
                    ioRequestContext.Cache.RegisterUsedBlock(block);

                    lock (m_LockObject)
                    {
                        m_LoadedCacheBlocks[cacheBlockOffset] = block;
                    }
                }
            }

            lock (m_LockObject)
            {
                m_PendingCacheBlockLoads.Remove(cacheBlockOffset);
            }

            SharedLockTrackingContext? result = loadContext.TrackingContext;

            ioRequestContext.ReleaseCacheBlockLoadContext(loadContext);

            if (readResult == false)
            {
                result?.Release(ioRequestContext);

                return null;
            }

            return result;
        }

        private static SharedLockTrackingContext WaitForPendingLoad(CacheBlockWaitToken? pendingBlockToken)
        {
            // Wait for the token and then load
            bool loadSuccessfull = pendingBlockToken.WaitForBlockLoad();

            if (loadSuccessfull)
            {
                return pendingBlockToken.GetContext();
            }

            return null;
        }

        private bool ReadToCacheBlock(CacheBlock block, ulong cacheBlockOffset)
        {
            switch (m_Cfg.ContentType)
            {
                case FileContentType.External:
                    using (var file = new FileStream(m_Cfg.ExternalContentPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        file.Seek((long)cacheBlockOffset, SeekOrigin.Begin);

                        uint bytesRead = (uint)file.Read(block.Bytes, 0, (int)CacheBlock.FixedSize);

                        block.ValidBytes = bytesRead;
                    }

                    return true;

                case FileContentType.Incremental:
                    {
                        ulong sanitizedStartOffset = Math.Min(cacheBlockOffset, m_Cfg.ContentLength);
                        ulong sanitizedEndOffset = Math.Min(cacheBlockOffset + CacheBlock.FixedSize, m_Cfg.ContentLength);
                        uint bytesToFill = (uint)Math.Min(sanitizedEndOffset - sanitizedStartOffset, CacheBlock.FixedSize);
                        ulong counter = sanitizedStartOffset;

                        for (uint index = 0; index < bytesToFill; ++index)
                        {
                            block.Bytes[index] = (byte)(counter & 0xff);
                            counter++;
                        }

                        block.ValidBytes = bytesToFill;
                    }

                    return true;

                default:
                    throw new NotImplementedException();
            }
        }

        // TODO: Return proper ID once the layer provides one
        public ulong FileID => FullObjectID;

        public void Vacate(IoRequestContext? ioRequestContext, CacheBlock block)
        {
            lock (m_LockObject)
            {
                m_LoadedCacheBlocks.Remove(block.Offset);
            }
        }
        public bool Flush(CacheBlock block)
        {
            Debug.Assert(false, "Attempting to flush cache block owned by read-only object. Read-only object does not support block content changes.");

            throw new NotSupportedException("Attempting to flush cache block owned by read-only object. Read-only object does not support block content changes.");
        }

        private object m_LockObject = new();

        private Dictionary<ulong, CacheBlock> m_LoadedCacheBlocks = new();
        private Dictionary<ulong, CacheBlockLoadContext> m_PendingCacheBlockLoads = new();

        internal override SystemErrorCode GetAttributes(IIoRequestContext context, out FileAttributes attributes)
        {
            attributes = FileAttributes.Normal;

            return SystemErrorCode.Success;
        }

        protected override void FillAttributesInternal(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            attributes.Attributes = (uint)FileAttributes.Normal;
            attributes.FileSize = FileSize;
            attributes.AllocationSize = (attributes.FileSize + 511) & (~((ulong)511));
            attributes.Id = FullObjectID;
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            // TODO: Use info from metadata
            creationTime = lastAccessTime = lastWriteTime = m_Layer.Volume.CreationTime;

            return SystemErrorCode.Success;
        }
        public ISerializableObject AsSerializable => throw new InvalidOperationException();

        internal override IoRequestResult GetEnumInfo(IoRequestContext ioRequestContext, out VolumeObjectEnumInfo info)
        {
#warning todo interpret exit code
            var result = GetAttributes(ioRequestContext, out FileAttributes fileAttributes);

            info = new VolumeObjectEnumInfo()
            {
#warning TODO type
                Attributes = (uint)fileAttributes,
                Size = FileSize,
                Name = Name.Original.Name,
                CreationTime = m_Layer.Volume.CreationTime,
                LastAccessTime = m_Layer.Volume.CreationTime,
                LastWriteTime = m_Layer.Volume.CreationTime,
                IsDeleted = m_IsDeletedObject,
                Id = FileID,
                Object = this
            };

            return IoRequestResult.Success;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (disposing)
            {
            }
        }
    }
}
