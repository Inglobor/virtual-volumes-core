using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Security;

using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Core.Stores;
using WW.VV.Layers.Local.Storage;

namespace WW.VV.Layers.Local
{
    interface ICachedContentOwner
    {
        bool ReadToCacheBlock(IoRequestContext ioRequestContext, CacheBlock block, ulong cacheBlockOffset);
        bool IsDeletedObject { get; }
        ISerializableObject MasterSerializable { get; }

        ulong FileID { get; }
    }

    /// <summary>
    /// Wraps functionality necessary for controlling cache blocks.
    /// </summary>
    internal class CachedContentManager : ICacheBlockOwner
    {
        // TMP:
        private Layer m_Layer;
        private ICachedContentOwner m_Owner;

        public CachedContentManager(Layer layer, ICachedContentOwner readerDelegate)
        {
            m_Layer = layer;
            m_Owner = readerDelegate;
        }

        public SharedLockTrackingContext? GetCacheBlock(IoRequestContext ioRequestContext, ulong cacheBlockOffset, out string debugTag)
        {
            debugTag = "none";

            // "Read this from cache", and it may take multiple tries since a cache block might be blocked by pending unload
            CacheBlock? loadedCacheBlock = null;
            CacheBlockWaitToken? pendingBlockToken = null;
            CacheBlockLoadContext? loadContext = null;

            try
            {
                while (true)
                {
                    bool cacheBlockAcquired = false;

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
                        debugTag = "AcquireAndBind";

                        return SharedLockTrackingContext.AcquireAndBind(ioRequestContext, loadedCacheBlock);
                    }

                    // Block is available but could not be locked -> release pending, retry
                    Thread.Yield();
                }

                if (pendingBlockToken != null)
                {
                    debugTag = "WaitForPengingLoad";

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
            CacheBlock? block = ioRequestContext.Cache.TryGetFreeBlock(ioRequestContext);
            bool readResult;

            if (block == null)
            {
                m_Layer.Volume.Logger.LogError("GetCacheBlock: failed to obtain cache block");

                RemoveFromBlockRegistry(ioRequestContext, cacheBlockOffset);
                readResult = false;
            }
            else
            {
                readResult = ReadToCacheBlock(ioRequestContext, block, cacheBlockOffset);

                if (readResult == false)
                {
                    m_Layer.Volume.Logger.LogError("GetCacheBlock: ReadToCacheBlock failed");

                    // Load failed, fail the op
                    ioRequestContext.Cache.RegisterUnusedBlock(block);

                    RemoveFromBlockRegistry(ioRequestContext, cacheBlockOffset);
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
                debugTag = "ReadFailed";

                return null;
            }

            debugTag = "Default";

            return result;
        }

        private static SharedLockTrackingContext? WaitForPendingLoad(CacheBlockWaitToken? pendingBlockToken)
        {
            // Wait for the token and then load
            bool loadSuccessfull = pendingBlockToken.WaitForBlockLoad();

            if (loadSuccessfull)
            {
                var trackingContext = pendingBlockToken.GetContext();

                Debug.Assert(trackingContext != null);

                return trackingContext;
            }

            return null;
        }

        private bool ReadToCacheBlock(IoRequestContext ioRequestContext, CacheBlock block, ulong cacheBlockOffset)
        {
            return m_Owner.ReadToCacheBlock(ioRequestContext, block, cacheBlockOffset);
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
            FrameContext frameContext = block.Context;

            return frameContext.SerializeBlock(block, m_Owner.MasterSerializable);
        }

        // private readonly object m_LockObject = new();
        // This is known to be "not safe", but I should never be exposing these objects (even as interfaces, right?) outside.
        private object LockObject => this;

        private Dictionary<ulong, CacheBlockAdapter>? m_PendingCacheBlocks = null;

        internal SystemErrorCode TrimCachedContent(IoRequestContext ioRequestContext, ulong offset)
        {
            // Update/ditch all local cache blocks beyond the offset
            List<ulong> offsets = new();
            ulong blockAlignedOffset = (offset / CacheBlock.FixedSize) * CacheBlock.FixedSize;

            lock (LockObject)
            {
                // Collect all cache block offsets beyond the trim offset
                if (m_PendingCacheBlocks != null)
                {
                    foreach (var entry in m_PendingCacheBlocks)
                    {
                        if (entry.Value.IsLoaded && (entry.Key >= blockAlignedOffset))
                        {
                            offsets.Add(entry.Key);
                        }
                    }

                }

                // Note that there cannot be any pending load block - I own (shall own) an IO range lock here so no concurrent IO in the range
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

                        if (currentBlock.TryAcquireExclusiveLock())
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

                if (currentOffset < offset)
                {
                    // Block begins in safe range and ends after it (per condition above) -> I need to update contents of the block to reflect length change
                    // I (shall) own a write lock on the range -> can update content

                    if (currentBlock.ValidBytes > (offset - currentOffset))
                    {
                        currentBlock.ValidBytes = (uint)(offset - currentOffset);
                    }

                    currentBlock.ReleaseExclusiveLock();

                    continue;
                }
                else
                {
                    // Entire block is in danger zone -> nuke it
                    // The block may be part of previous frame in which case it needs to be flushed.
                    // The block _may_ be marked for serialization in current frame, this needs to be undone.
                    // Both is being handled by the method
                    currentBlock.UnregisterFromSerialization(ioRequestContext);

                    ioRequestContext.Cache.HandleUsedLockedBlockRelease(ioRequestContext, currentBlock);
                }
            }

            return SystemErrorCode.Success;
        }

        //internal override bool Flush(IoRequestContext ioRequestContext)
        //{
        //    bool result = AbandonAllCacheBlocks(ioRequestContext);

        //    result &= base.Flush(ioRequestContext);

        //    return result;
        //}

        public bool AbandonAllCacheBlocks(IoRequestContext ioRequestContext)
        {
            bool result = true;

            // TODO: No IO expected at this point..
            while (true)
            {
                List<ulong> offsets = new();

                lock (LockObject)
                {
                    // Collect all cache block offsets beyond the trim offset
                    if (m_PendingCacheBlocks == null)
                    {
                        return result;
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

                            if (currentBlock.NeedsFlush2 && (m_Owner.IsDeletedObject == false) && result)
                            {
                                // Only flush if the file is relevant & there are no failures
                                if (currentBlock.SynchronizeToFrame(ioRequestContext) == false)
                                {
                                    m_Layer.Volume.Logger.LogError("Failed to synchronize cache block {ID} to frame boundary", currentBlock.ID);
                                    result = false;
                                }
                            }
                            
                            if (currentBlock.TryAcquireExclusiveLock())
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

                    // Entire block is in danger zone -> nuke it
                    // The block may be part of previous frame in which case it needs to be flushed.
                    // The block _may_ be marked for serialization in current frame, this needs to be undone.
                    // Both is being handled by the method
                    ioRequestContext.Cache.HandleUsedLockedBlockRelease(ioRequestContext, currentBlock);
                }
            }
        }

        public ulong FileID => m_Owner.FileID;
        public ISerializableObject AsSerializable => m_Owner.MasterSerializable;
    }
}
