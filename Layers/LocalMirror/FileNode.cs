using Microsoft.Extensions.Logging;

using System.Diagnostics;

using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Common;


namespace WW.VV.Layers.LocalMirror
{
    internal class FileNode : ChildNode, ICacheBlockOwner
    {
        private string m_ContentPath;

        public FileNode(Layer layer, DirectoryNode parent, CanonicObjectName name, string contentPath) :
            base(layer, parent, name)
        {
            m_Layer = layer;
            m_Parent = parent;

            Name = name;
            m_ContentPath = contentPath;
        }

        private ulong FileSize
        {
            get
            {
                EnsureContentIsInitialized();

                return m_FileSize;
            }
        }

        private bool m_Initialized = false;
        private readonly object m_InitializationLock = new();

        private void EnsureContentIsInitialized()
        {
            lock (m_InitializationLock)
            {
                if (m_Initialized)
                {
                    return;
                }

                Platform_GetFileInfo();

                m_Initialized = true;
            }
        }

        private void Platform_GetFileInfo()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                using (var stream = File.Open(m_ContentPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var byHandleInfo = new WinAPI.Native.BY_HANDLE_FILE_INFORMATION();
                    bool result = WinAPI.Native.GetFileInformationByHandle(stream.SafeFileHandle.DangerousGetHandle(), ref byHandleInfo);

                    Debug.Assert(result);

                    FileID = byHandleInfo.FileIndex;

                    m_CreationTimeUtc = byHandleInfo.CreationTime.AsTime.ToUniversalTime();
                    m_LastAccessTimeUtc = byHandleInfo.LastAccessTime.AsTime.ToUniversalTime();
                    m_LastWriteTimeUtc = byHandleInfo.LastWriteTime.AsTime.ToUniversalTime();

                    m_Attributes = (FileAttributes)byHandleInfo.FileAttributes;
                    m_FileSize = byHandleInfo.FileSize;
                }
            }
            else
            {
                FileInfo byHandleInfo = new FileInfo(m_ContentPath);

                // TODO: Use fstat
                FileID = m_ObjectID;

                m_CreationTimeUtc = byHandleInfo.CreationTime.ToUniversalTime();
                m_LastAccessTimeUtc = byHandleInfo.LastAccessTime.ToUniversalTime();
                m_LastWriteTimeUtc = byHandleInfo.LastWriteTime.ToUniversalTime();

                m_Attributes = byHandleInfo.Attributes;
                m_FileSize = (ulong) byHandleInfo.Length;
            }
        }

        // Attributes
        private DateTime m_CreationTimeUtc;
        private DateTime m_LastAccessTimeUtc;
        private DateTime m_LastWriteTimeUtc;

        private FileAttributes m_Attributes;
        private ulong m_FileSize;

        internal SystemErrorCode Read(IoRequestContext ioRequestContext, ulong readOffset, ref BufferAdapter buffer, uint length, out uint bytesRead)
        {
            bytesRead = 0;

            // Cache time!
            // Here I expect to have underlying resource ready - some of it may be cached already, some may be "in progress"
            ulong cacheBlockOffset = ((readOffset / CacheBlock.FixedSize) * CacheBlock.FixedSize);
            ulong terminalReadOffset = Math.Min(readOffset + length, m_FileSize);
            bool readingToEnd = (terminalReadOffset == m_FileSize);

            // TODO: terminal offset needs to be derived from actual content length!!

            while (cacheBlockOffset < terminalReadOffset)
            {
                if (ProcessSingleBlock(ioRequestContext, cacheBlockOffset, readOffset, ref buffer, bytesRead, length, out uint blockBytesRead) == false)
                {
                    m_Layer.Volume.Logger.LogError("Local mirror layer: file node: read failing, file '{Path}': failed to process block at '{Offset}'.", Name, cacheBlockOffset);

                    return SystemErrorCode.ReadFault;
                }

                // TODO: Migrate this to other read impls or pull this up to parent type!
                uint blockReadStart = (uint)(readOffset + bytesRead - cacheBlockOffset);
                uint expectedReadLength = (uint)Math.Min(terminalReadOffset - cacheBlockOffset, CacheBlock.FixedSize) - blockReadStart;

                if (expectedReadLength != blockBytesRead)
                {
                    m_Layer.Volume.Logger.LogError("Local mirror layer: file node: read failing, file '{Path}': block at '{Offset}': IO inconsistency: Expected to read {Expected}, read {Actual}.", Name, cacheBlockOffset, expectedReadLength, blockBytesRead);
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

                if (cacheBlockContext == null)
                {
                    blockBytesRead = 0;

                    m_Layer.Volume.Logger.LogError("Local mirror layer: file node: file '{Path}': failed to acquire cache block at '{Offset}'.", Name, cacheBlockOffset);

                    return false;
                }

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

        private SharedLockTrackingContext? GetCacheBlock(IoRequestContext ioRequestContext, ulong cacheBlockOffset)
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
                m_Layer.Volume.Logger.LogError("GetCacheBlock: failed to obtain cache block");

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

            loadContext.Complete(ioRequestContext, readResult);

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
                var trackingContext = pendingBlockToken.GetContext();

                Debug.Assert(trackingContext != null);

                return trackingContext;
            }
            else
            {
                Debug.Assert(false);
            }

            return null;
        }

        private bool ReadToCacheBlock(CacheBlock block, ulong cacheBlockOffset)
        {
#warning TODO: Trivial implementation
            using (var file = new FileStream(m_ContentPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                file.Seek((long)cacheBlockOffset, SeekOrigin.Begin);

                uint bytesRead = (uint)file.Read(block.Bytes, 0, (int)CacheBlock.FixedSize);

                block.ValidBytes = bytesRead;
            }

            return true;

#warning TODO Acquire ref to cached handle, update its timestamp, ...
            // Ensure I have the handle owners linked in layer and checked here and there ~ like through m_Volume.Cache.OnBackgroundTasksTick();

            //m_Layer.Volume.Fail($"Method '{nameof(ReadToCacheBlock)}' is not implemented properly");

            //block.ValidBytes = 0;

            //return false;
        }

        public ulong FileID { get; private set; }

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

        private readonly object m_LockObject = new();

        private readonly Dictionary<ulong, CacheBlock> m_LoadedCacheBlocks = new();
        private readonly Dictionary<ulong, CacheBlockLoadContext> m_PendingCacheBlockLoads = new();

        protected override void FillAttributesInternal(IoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            // TODO: Make sure this only gets called in public entry points!
            EnsureContentIsInitialized();

            attributes.Attributes = (uint)/*FileAttributes.Normal*/ m_Attributes;
            attributes.FileSize = FileSize;
            attributes.AllocationSize = (attributes.FileSize + 511) & (~((ulong) 511));
            attributes.Id = FileID;
            attributes.SecurityAttributes = InferSecurityAttributes();

            attributes.CreationTime = m_CreationTimeUtc.ToInteropFileTime();
            attributes.LastAccessTime = m_LastAccessTimeUtc.ToInteropFileTime();
            attributes.LastWriteTime = m_LastWriteTimeUtc.ToInteropFileTime();
        }

        private SecurityAttributes InferSecurityAttributes()
        {
            PosixPermissions permissions = PosixPermissions.AllAccess;

            if ((m_Attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly)
            {
                permissions &= ~PosixPermissions.AllWrite;
            }

            return new() { TraditionalPermissions = permissions };
        }

        internal override SystemErrorCode GetAttributes(IoRequestContext context, out FileAttributes attributes)
        {
            EnsureContentIsInitialized();

            attributes = m_Attributes;

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            // TODO: Make sure this only gets called in public entry points!
            EnsureContentIsInitialized();

            creationTime = m_CreationTimeUtc;
            lastAccessTime = m_LastAccessTimeUtc;
            lastWriteTime = m_LastWriteTimeUtc;

            return SystemErrorCode.Success;
        }
        public ISerializableObject AsSerializable => throw new InvalidOperationException();

        internal override VolumeObjectEnumInfo GetEnumInfo()
        {
            EnsureContentIsInitialized();

            return new VolumeObjectEnumInfo()
            {
                Attributes = (uint)m_Attributes,
                Size = m_FileSize,
                Name = Name.Original.Name,
                CreationTime = m_CreationTimeUtc,
                LastAccessTime = m_LastAccessTimeUtc,
                LastWriteTime = m_LastWriteTimeUtc,
                SecurityAttributes = InferSecurityAttributes(),
                Id = FileID,
                Object = this
            };
        }
    }
}
