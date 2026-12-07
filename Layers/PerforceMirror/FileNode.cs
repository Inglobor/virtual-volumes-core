using Microsoft.Extensions.Logging;

using System.Diagnostics;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Common;


namespace WW.VV.Layers.PerforceMirror
{
    internal class FileNode : ChildNode, ICacheBlockOwner
    {
        private string m_DepotPath;
        private IP4ObjectHandle? m_P4Handle;
        private bool m_SizeIsInitialized;

        /// <summary>
        /// If set the file type grants file size reported by server is valid on client as well - id est the file is not a subject to CRLF conversion.
        /// </summary>
#warning TODO: Is this needed?
        private bool m_IsSubjectToLineEndTreatment => m_TypeFlags.IsTextual();
        private FileTypeFlags m_TypeFlags;

        private bool m_HandleIsInitialized;

        private ulong m_Revision;

        public ulong FileID => ObjectID;

        public FileNode(Layer layer, DirectoryNode parent, CanonicObjectName name, IP4FileInfo file) :
            base(layer, parent, name, file.ID)
        {
            m_Layer = layer;
            m_Parent = parent;

            m_DepotPath = file.ParentDepotPath.EndsWith('/') ? (file.ParentDepotPath + name.Original.Name) : (file.ParentDepotPath + "/" + name.Original.Name);
            m_Revision = file.Revision;

            // The "last write time" as provided by P4 is time of write of the file on local machine before commit. Changelist time is time of the commit so technically "write" in terms of source control changes.
            // TODO: Incoming time here is >>not<< marked as UTC though the value >>is<< UTC, needs to be fixed upstream.
            m_CreationTimeUtc = new DateTime(file.LastWriteTime.Ticks, DateTimeKind.Utc);
            m_LastWriteTimeUtc = new DateTime(file.ChangelistTime.Ticks, DateTimeKind.Utc);
            m_LastAccessTimeUtc = new DateTime(file.ChangelistTime.Ticks, DateTimeKind.Utc);

            Debug.Assert(file.TypeFlags != FileTypeFlags.Undefined);

            if (file.TypeFlags.IsTextual())
            {
                m_FileSize = file.Length.GetValueOrDefault(0);
                m_SizeIsInitialized = false;
            }
            else
            {
                m_FileSize = file.Length.GetValueOrDefault(0);
                m_SizeIsInitialized = file.Length.HasValue;
            }

            m_TypeFlags = file.TypeFlags;
            m_Attributes = m_TypeFlags.GetAttributes(layer.IsReadOnly);

            m_IsDeletedObject = file.IsDeleted;
        }

        private ulong GetFileSize(SubContext context)
        {
            EnsureSizeIsInitialized(context);

            return m_FileSize;
        }

        private object GetInitializationLock()
        {
            return this;
        }

        private void EnsureHandleIsInitializedUnsafe(SubContext context)
        {
            if (m_HandleIsInitialized)
            {
                return;
            }

            // TODO: Use ErrorCode
            // TODO?: I need the _file_ revision at some point, is this level a good place?
            m_P4Handle = this.Layer.ContentServer.GetFileHandle(context.ServerCtx, Layer.Server, m_DepotPath, (uint)m_Revision, Layer.Revision, this.m_IsSubjectToLineEndTreatment);
            m_HandleIsInitialized = true;
        }
        private void EnsureHandleIsInitialized(SubContext context)
        {
            lock (GetInitializationLock())
            {
                EnsureHandleIsInitializedUnsafe(context);
            }
        }

        /// <summary>
        /// Ensures file size is initialized.
        /// </summary>
        private bool EnsureSizeIsInitialized(SubContext context)
        {
            if (m_SizeIsInitialized)
            {
                return true;
            }

            lock (GetInitializationLock())
            {
                if (m_SizeIsInitialized)
                {
                    return true;
                }

                EnsureHandleIsInitializedUnsafe(context);

                // TODO: Use ErrorCode
                if (this.Layer.ContentServer.GetFileLength(context.ServerCtx, m_P4Handle!, out ulong fileSize, GetFileSizeEstimate()) == false)
                {
                    return false;
                }

                m_FileSize = fileSize;
                m_SizeIsInitialized = true;
            }

            return true;
        }

        // Attributes
        private DateTime m_CreationTimeUtc;
        private DateTime m_LastAccessTimeUtc;
        private DateTime m_LastWriteTimeUtc;

        private FileAttributes m_Attributes;

        // File size is 'optional' - may need to be fetched on the fly/asynchronously.
        private ulong m_FileSize;

        internal SystemErrorCode Read(IoRequestContext ioRequestContext, ulong readOffset, ref BufferAdapter buffer, uint length, out uint bytesRead)
        {
            bytesRead = 0;

            var layerContext = Layer.GetSubContext(ioRequestContext);

            EnsureSizeIsInitialized(layerContext);

            // Cache time!
            // Here I expect to have underlying resource ready - some of it may be cached already, some may be "in progress"
            ulong cacheBlockOffset = ((readOffset / CacheBlock.FixedSize) * CacheBlock.FixedSize);
            ulong terminalReadOffset = Math.Min(readOffset + length, m_FileSize);
            bool readingToEnd = (terminalReadOffset == m_FileSize);

            ulong saneReadOffset = Math.Min(readOffset, m_FileSize);

            while (cacheBlockOffset < terminalReadOffset)
            {
                // TODO: Migrate this to other read impls or pull this up to parent type!
                uint blockReadStart = (uint) (saneReadOffset + bytesRead - cacheBlockOffset);
                uint expectedReadLength = (uint) Math.Min(terminalReadOffset - cacheBlockOffset, CacheBlock.FixedSize) - blockReadStart;

                if (ProcessSingleBlock(ioRequestContext, cacheBlockOffset, saneReadOffset, ref buffer, bytesRead, length, expectedReadLength, out uint blockBytesRead) == false)
                {
                    m_Layer.Volume.Logger.LogError("P4 mirror layer: file node: read failing, file '{Path}': failed to process block at '{Offset}'.", Name, cacheBlockOffset);

                    return SystemErrorCode.ReadFault;
                }

                if (expectedReadLength != blockBytesRead)
                {
                    m_Layer.Volume.Logger.LogError("P4 mirror layer: file node: read failing, file '{Path}': block at '{Offset}': IO inconsistency: Expected to read {Expected}, read {Actual}.", Name, cacheBlockOffset, expectedReadLength, blockBytesRead);
                    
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

        private bool ProcessSingleBlock(IoRequestContext ioRequestContext, ulong cacheBlockOffset, ulong readOffset, ref BufferAdapter buffer, uint bytesReadAlready, uint length, uint expectedReadLength, out uint blockBytesRead)
        {
            SharedLockTrackingContext? cacheBlockContext = null;

            try
            {
                cacheBlockContext = GetCacheBlock(ioRequestContext, cacheBlockOffset, expectedReadLength);

                if (cacheBlockContext == null)
                {
                    blockBytesRead = 0;

                    m_Layer.Volume.Logger.LogError("P4 mirror layer: file node: file '{Path}': failed to acquire cache block at '{Offset}'.", Name, cacheBlockOffset);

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

        private SharedLockTrackingContext GetCacheBlock(IoRequestContext ioRequestContext, ulong cacheBlockOffset, uint minimalExpectedLength)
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

                    lock (LockObject)
                    {
                        bool found = (m_PendingCacheBlocks?.TryGetValue(cacheBlockOffset, out CacheBlockAdapter adapter) == true);

                        if (found && adapter!.IsLoadPending)
                        {
                            pendingBlockToken = adapter.LoadContext!.RegisterForReadLock(ioRequestContext);

                            break;
                        }
                        else if (found && adapter!.IsLoaded)
                        {
                            loadedCacheBlock = adapter.Block!;
                            cacheBlockAcquired = loadedCacheBlock.TryAcquireReadLock();
                        }
                        else
                        {
                            // Not pending yet -> go for it
                            if (m_PendingCacheBlocks == null)
                            {
                                m_PendingCacheBlocks = ioRequestContext.AcquireCacheBlockSet();
                            }

                            loadContext = ioRequestContext.AcquireCacheBlockLoadContext();
                            m_PendingCacheBlocks[cacheBlockOffset] = new(loadContext);

                            break;
                        }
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

#warning TODO: This is not exception-safe
            // I am responsible for actual load -> fetch the cache block and then do actual IO 
            var layerContext = Layer.GetSubContext(ioRequestContext);

            bool readResult;
            CacheBlock? block = ioRequestContext.Cache.TryGetFreeBlock(ioRequestContext);

            if (block == null)
            {
                m_Layer.Volume.Logger.LogError("GetCacheBlock: failed to obtain cache block");

                readResult = false;
                RemoveFromBlockRegistry(ioRequestContext, cacheBlockOffset);
            }
            else
            {
                readResult = ReadToCacheBlock(layerContext, block, cacheBlockOffset, minimalExpectedLength);

                if (readResult == false)
                {
                    // Load failed, fail the op
                    ioRequestContext.Cache.RegisterUnusedBlock(block);

                    RemoveFromBlockRegistry(ioRequestContext, cacheBlockOffset);

                    m_Layer.Volume.Logger.LogError("P4 mirror layer: file node: '{Path}': block at '{Offset}': read failed.", Name, cacheBlockOffset);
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

                    lock (LockObject)
                    {
                        m_PendingCacheBlocks[cacheBlockOffset] = new(block);
                    }
                }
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

        private ulong GetFileSizeEstimate()
        {
            if (m_SizeIsInitialized)
            {
                return m_FileSize;
            }

            return ulong.MaxValue;
        }

        private bool ReadToCacheBlock(SubContext context, CacheBlock block, ulong cacheBlockOffset, uint minimalExpectedLength)
        {
            EnsureHandleIsInitialized(context);

#warning Trivial implementation
            // TODO: Use ErrorCode
            bool result = this.Layer.ContentServer.GetFileContent(context.ServerCtx, m_P4Handle!,
                block.Bytes, cacheBlockOffset, CacheBlock.FixedSize, out uint bytesRead, minimalExpectedLength, GetFileSizeEstimate());

            block.ValidBytes = bytesRead;

            if (bytesRead < minimalExpectedLength)
            {
                Layer.Volume.Logger.LogError("File {Name}: offset {Offset}: minimal expected read length not fulfilled when reading from CS ({Minimal} (expected) vs. {Actual} (actual)) [res: {Result}]", Name, cacheBlockOffset, minimalExpectedLength, bytesRead, result);
            }
            else if (result == false)
            {
                Layer.Volume.Logger.LogError("File {Name}: offset {Offset}: CS read failed", Name, cacheBlockOffset);
            }

            return true;
        }

        public void Vacate(IoRequestContext? ioRequestContext, CacheBlock block)
        {
            ulong key = block.Offset;

            RemoveFromBlockRegistry(null, key);
        }

        private void RemoveFromBlockRegistry(IoRequestContext? ioRequestContext, ulong key)
        {
            Dictionary<ulong, CacheBlockAdapter>? setToRelease = null;

            lock (LockObject)
            {
                m_PendingCacheBlocks.Remove(key);

                if (m_PendingCacheBlocks.Any())
                {
                    return;
                }

                setToRelease = m_PendingCacheBlocks;
                m_PendingCacheBlocks = null;
            }

            ioRequestContext?.ReleaseCacheBlockSet(setToRelease);
        }

        public bool Flush(CacheBlock block)
        {
            Debug.Assert(false, "Attempting to flush cache block owned by read-only object. Read-only object does not support block content changes.");

            throw new NotSupportedException("Attempting to flush cache block owned by read-only object. Read-only object does not support block content changes.");
        }

        // private readonly object m_LockObject = new();
        // This is known to be "not safe", but I should never be exposing these objects (even as interfaces, right?) outside.
        private object LockObject => this;

        private Dictionary<ulong, CacheBlockAdapter>? m_PendingCacheBlocks = null;

        protected override void FillAttributesInternal(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            var layerContext = Layer.GetSubContext(ioRequestContext as IoRequestContext);   // TODO: Cast, method should be moved to interface

            // TODO: Make sure this only gets called in public entry points!
            EnsureSizeIsInitialized(layerContext);

            attributes.Attributes = (uint)/*FileAttributes.Normal*/ m_Attributes;
            attributes.FileSize = GetFileSize(layerContext);
            attributes.AllocationSize = (attributes.FileSize + 511) & (~((ulong)511));

            attributes.Id = ObjectID;

            attributes.CreationTime = m_CreationTimeUtc.ToInteropFileTime();
            attributes.LastAccessTime = m_LastAccessTimeUtc.ToInteropFileTime();
            attributes.LastWriteTime = m_LastWriteTimeUtc.ToInteropFileTime();
            attributes.SecurityAttributes = new() { TraditionalPermissions = m_TypeFlags.GetPosixPermissions(m_Layer.IsReadOnly) };
        }

        internal override SystemErrorCode GetAttributes(IIoRequestContext context, out FileAttributes attributes)
        {
            attributes = m_Attributes;

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            // TODO: Make sure this only gets called in public entry points!
            creationTime = m_CreationTimeUtc;
            lastAccessTime = m_LastAccessTimeUtc;
            lastWriteTime = m_LastWriteTimeUtc;

            return SystemErrorCode.Success;
        }
        public ISerializableObject AsSerializable => throw new InvalidOperationException();

        internal override IoRequestResult GetEnumInfo(IoRequestContext context, out VolumeObjectEnumInfo info)
        {
            // TODO I'm lil concerned about "on how many places do I do this, including the ensure check. I should at least be passing the layerContext from above here.
            var layerContext = Layer.GetSubContext(context);

            if (EnsureSizeIsInitialized(layerContext) == false)
            {
                info = default;

                Layer.Volume.Logger.LogWarning("Failed to initialize file size for {File}", m_DepotPath);

                return new IoRequestResult(false);
            }

            try
            {
                info = new VolumeObjectEnumInfo()
                {
                    Attributes = (uint) m_Attributes,
                    Size = m_FileSize,
                    Name = Name.Original.Name,
                    CreationTime = m_CreationTimeUtc,
                    LastAccessTime = m_LastAccessTimeUtc,
                    LastWriteTime = m_LastWriteTimeUtc,
                    IsDeleted = m_IsDeletedObject,
                    SecurityAttributes = new() { TraditionalPermissions = m_TypeFlags.GetPosixPermissions(m_Layer.IsReadOnly) },
                    Id = ObjectID,
                    Object = this
                };
            }
            catch (NullReferenceException)
            {
                m_Layer.Volume.Logger.LogCritical("P4 mirror layer: NRE: '{Name1}', '{Name2}', '{Name3}', '{Name4}', {Path}", Name, Name?.Original, Name?.Original?.Name, Name?.Canonic, m_DepotPath);

                throw;
            }

            return IoRequestResult.Success;
        }

        internal override SystemErrorCode GetSecurityAttributes(IIoRequestContext context, out SecurityAttributes attributes)
        {
            attributes = new() { TraditionalPermissions = m_TypeFlags.GetPosixPermissions(m_Layer.IsReadOnly) };

            return SystemErrorCode.Success;
        }

        internal override void Finalize0(IoRequestContext ioRequestContext)
        {
            AbandonAllCacheBlocks(ioRequestContext);

            base.Finalize0(ioRequestContext);
        }

        private void AbandonAllCacheBlocks(IoRequestContext ioRequestContext)
        {
            while (true)
            {
                List<ulong> offsets = new();

                lock (LockObject)
                {
                    // Collect all cache block offsets beyond the trim offset
                    if (m_PendingCacheBlocks == null)
                    {
                        return;
                    }

                    foreach (var entry in m_PendingCacheBlocks)
                    {
                        offsets.Add(entry.Key);
                    }
                }

                // Now let's keep on cleaning up while there are any cache blocks covering given range
                while (offsets.Any())
                {
                    ulong currentOffset = offsets.Last();
                    CacheBlock currentBlock;
                    bool blockLocked = false;

                    lock (LockObject)
                    {
                        if ((m_PendingCacheBlocks?.TryGetValue(currentOffset, out var currentBlockAdapter) == true) && (currentBlockAdapter.IsLoaded))
                        {
                            currentBlock = currentBlockAdapter.Block!;

                            if (currentBlock.NeedsFlush2)
                            {
                                // TODO: This can never happen for P4 file
                                Debug.Assert(false, "P4 file cache block is dirty?");
                            }
                            else if (currentBlock.TryAcquireExclusiveLock())
                            {
                                blockLocked = true;
                                offsets.RemoveAt(offsets.Count - 1);
                            }
                        }
                        else
                        {
                            // Not in cache anymore, perhaps due to cache-induced removal -> no need to deal with it
                            offsets.RemoveAt(offsets.Count - 1);

                            continue;
                        }
                    }

                    if (blockLocked == false)
                    {
                        // Could not lock -> collision with the cache cleanup
                        Thread.Yield();

                        continue;
                    }

                    ioRequestContext.Cache.HandleUsedLockedBlockRelease(ioRequestContext, currentBlock);
                }
            }
        }
    }
}
