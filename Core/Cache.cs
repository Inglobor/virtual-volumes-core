using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Core
{
    public class Cache: IDisposable
    {
        private readonly object m_FreeBlockPoolLock = new();
        private readonly object m_UsedBlockPoolLock = new();

        private CacheBlock? m_FreeBlocksPool;
        private readonly CacheBlock m_UsedBlockPoolAnchor = CacheBlock.CreateAnchor();
        private readonly CacheBlock m_DirtyBlockPoolAnchor;

        private readonly uint m_MaximumCacheSize = 128;

        public uint MaximumCacheSize => m_MaximumCacheSize;

        private ulong m_CacheBlocksCreated;
        private ulong m_CacheBlocksAlive;

        public ulong CacheBlocksCreated => Interlocked.Read(ref m_CacheBlocksCreated);
        public ulong CacheBlocksAlive
        {
            get
            {
                lock (m_FreeBlockPoolLock)
                {
                    return m_CacheBlocksAlive;
                }
            }
        }

        private ILogger m_Logger;

        public void RegisterUsedBlock(CacheBlock block)
        {
            Debug.Assert(block.Next == null);
            Debug.Assert(block.Previous == null);

            lock (m_UsedBlockPoolLock)
            {
                m_UsedBlockPoolAnchor.LinkNext(block);
            }
        }

        private WW.VV.Common.Configuration.Cache m_Configuration = new();

        public WW.VV.Common.Configuration.Cache Configuration => m_Configuration;

        public Cache(WW.VV.Common.Configuration.Cache configuration, ILogger logger):
            this(logger, configuration.BlockCount)
        {
            m_Configuration = configuration;
        }

        public Cache(ILogger logger, uint maximumCacheSize = 128)
        {
            m_Logger = logger;
            m_MaximumCacheSize = maximumCacheSize;

            m_WriteThreshold = (maximumCacheSize / 16);

            m_DirtyBlockPoolAnchor = m_UsedBlockPoolAnchor;
        }

        private bool m_WantsWakeUp;
        private AutoResetEvent m_MaintenanceThreadFreeEvent = new(false);

        /// <summary>
        /// Obtains a cache block. Note that the cache block may NOT be cleared of previous content (TODO).
        /// </summary>
        public CacheBlock? TryGetFreeBlock(IoRequestContext? ioRequestContext)
        {
            CacheBlock? cacheBlock = null;
            int dbgYields = 0;
            const int MaxDbgYields = 1024;

            while (true)
            {
                bool allocateNewBlock = false;

                lock (m_FreeBlockPoolLock)
                {
                    CacheBlock? freeBlock = m_FreeBlocksPool;

                    if (freeBlock != null)
                    {
                        m_FreeBlocksPool = freeBlock.Next;

                        if (m_FreeBlocksPool != null)
                        {
                            m_FreeBlocksPool.Previous = null;
                        }

                        freeBlock.Next = null;
                        freeBlock.Previous = null;

                        return freeBlock;
                    }

                    if (m_CacheBlocksAlive < m_MaximumCacheSize)
                    {
                        allocateNewBlock = true;
                        m_CacheBlocksAlive++;
                    }
                }

                // No free blocks available, create a new one if possible
                if (allocateNewBlock)
                {
                    // This one is accounted for already in "alive" counter
                    // TODO: I don't like the architecture here, it is easy to leak ref by client action..?
                    return CreateNewBlock();
                }

                // No free blocks available nor allocable, free one up if possible
                bool locked = false;

                lock (m_UsedBlockPoolLock)
                {
                    cacheBlock = m_UsedBlockPoolAnchor.Previous;

                    while (object.ReferenceEquals(cacheBlock, m_UsedBlockPoolAnchor) == false)
                    {
                        // `cacheBlock` has to be valid here as the buffer is circular
                        if (cacheBlock!.TryAcquireExclusiveLock() == true)
                        {
                            cacheBlock.Unlink();
                            cacheBlock.UnlinkDirty();
                            locked = true;

                            break;
                        }

                        // Try next one
                        cacheBlock = cacheBlock.Previous;
                    }
                }

                if (locked)
                {
                    break;
                }

                // Could not lock the tail -> delay
                // TODO: Yield or wait for some sort of event (pulse)
                dbgYields++;

                if (dbgYields >= MaxDbgYields)
                {
                    //Debug.Assert(false, "Too many yields when waiting for a block lock");
                }

                //Thread.Yield();

                lock (m_UsedBlockPoolLock)
                {
                    m_WantsWakeUp = true;
                }

                m_MaintenanceThreadFreeEvent.WaitOne(1);
            }

            // Here I have a block locked exclusively -> (flush it and) yield
            if (cacheBlock.NeedsFlush2)
            {
                InitiateCacheMaintenance();

                if (cacheBlock.Flush() == false)
                {
                    lock (m_UsedBlockPoolLock)
                    {
                        m_UsedBlockPoolAnchor.Previous!.LinkNext(cacheBlock);
                        // Note: The block is still linked in dirty chain as failed flush ensures that
                    }

                    cacheBlock.ReleaseExclusiveLock();

                    return null;
                }
            }

            cacheBlock.Vacate(ioRequestContext);

            // TODO: Again, this plain "here you go" to the caller promotes leaks etc.
            cacheBlock.ReleaseExclusiveLock();

            return cacheBlock;
        }

        private void PerformCacheMaintenance(bool forced)
        {
            if (PerformCacheMaintenanceInternal(forced) == false)
            {
                m_Logger.LogError("Failed to perform cache maintenance");
            }

            lock (m_MaintenanceTaskLock)
            {
                if (m_CacheMaintenanceTask.Status == TaskStatus.Running)
                {
                    m_CacheMaintenanceTask = null;
                }
            }
        }
        private bool PerformCacheMaintenanceInternal(bool forced)
        {
            List<CacheBlock> cacheBlocks = new List<CacheBlock>(8);
            uint maxProbeLength = (m_MaximumCacheSize / 8);

            while (true)
            {
                uint locks = 0;
                bool lockCollision = false;

                lock (m_UsedBlockPoolLock)
                {
                    uint totalProbes = 0;
                    CacheBlock current = m_DirtyBlockPoolAnchor.DirtyPrevious;

                    if (object.ReferenceEquals(current, m_DirtyBlockPoolAnchor))
                    {
                        break;
                    }

                    while (/*totalProbes < maxProbeLength && */object.ReferenceEquals(current, m_DirtyBlockPoolAnchor) == false)
                    {
                        totalProbes++;

                        if (current.TryAcquireReadLock() == false)
                        {
                            lockCollision = true;

                            break;
                        }

                        cacheBlocks.Add(current);
                        locks++;

                        var x = current;

                        current = current.DirtyPrevious;

                        x.UnlinkDirty();

                        if (locks == 1)
                        {
                            break;
                        }
                    }

                    if (totalProbes == maxProbeLength && locks == 0)
                    {
                        break;
                    }
                }

                if (locks == 0)
                {
                    if (lockCollision == false)
                    {
                        // the whole probed range is flushed -> nothing to do
                        break;
                    }

                    // Stopped dead due to a lock collision -> delay
                    // Can happen easily when the flush is aggressive
                    //Debug.Assert(false, "OOC, why is anyone holding exclusive lock to an object in tail section of the cache?");
                    Thread.Yield();
                }
                else
                {
                    // I have a bunch of blocks share-locked & I can flush them
                    foreach (var item in cacheBlocks)
                    {
                        // Here I don't care if the flush fails
                        bool flushResult = item.Flush();

                        item.ReleaseShareableLock();

                        if (flushResult == false)
                        {
                            m_Logger.LogError("Failed to flush cache block {BlockID}", item.ID);

                            return false;
                        }

                        bool setIt = false;

                        lock (m_UsedBlockPoolLock)
                        {
                            setIt = m_WantsWakeUp;
                            m_WantsWakeUp = false;
                        }

                        if (setIt)
                        {
                            m_MaintenanceThreadFreeEvent.Set();
                        }
                    }
                }

                cacheBlocks.Clear();
            }

            return true;
        }

        private int m_Writes = 0;
        private uint m_WriteThreshold = 0;

        /// <summary>
        /// Marks the blocks as just used and dirty for main cache purposes. Note that it is possible the block is _not_ dirty at this point already since it may get flushed before this call is done.
        /// </summary>
        /// <param name="block"></param>
        public void TmpNotifyWrite(CacheBlock block)
        {
            lock (m_UsedBlockPoolLock)
            {
                block.Unlink();
                block.UnlinkDirty();

                m_UsedBlockPoolAnchor.LinkNext(block);
                m_DirtyBlockPoolAnchor.LinkNextDirty(block);
            }

            if (Interlocked.Increment(ref m_Writes ) > m_WriteThreshold)
            {
                Interlocked.Exchange(ref m_Writes, 0);
                InitiateCacheMaintenance(true);
            }
        }

        private CacheBlock CreateNewBlock()
        {
            Interlocked.Increment(ref m_CacheBlocksCreated);

            return new CacheBlock(this);
        }

        public void RegisterUnusedBlock(CacheBlock block)
        {
            lock (m_FreeBlockPoolLock)
            {
                block.Next = m_FreeBlocksPool;
                m_FreeBlocksPool = block;
            }
        }

        protected bool m_DisposedValue;
        protected bool m_DisposingValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                m_DisposingValue = true;

                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    WaitForCacheMaintenanceTask();

                    ClearCacheBlocks(null);
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                m_DisposedValue = true;
            }
        }

        //~Cache()
        //{
        //    // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        //    Dispose(disposing: false);
        //}

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        private void ClearCacheBlocks(IoRequestContext? ioRequestContext)
        {
            while (true)
            {
                CacheBlock? cacheBlock = null;

                lock (m_UsedBlockPoolLock)
                {
                    if (object.ReferenceEquals(m_UsedBlockPoolAnchor.Next, m_UsedBlockPoolAnchor))
                    {
                        return;
                    }

                    if (m_UsedBlockPoolAnchor.Previous!.TryAcquireExclusiveLock() == true)
                    {
                        cacheBlock = m_UsedBlockPoolAnchor.UnlinkPrevious();
                    }
                }

                if (cacheBlock == null)
                {
                    // Could not lock the tail -> delay
                    // TODO: Yield or wait for some sort of event (pulse)
                    Thread.Yield();

                    Debug.Assert(false, "Cache is not expected to be blocked/in use during shutdown");
                }
                else
                {
                    // Here I have a block locked exclusively -> (flush it and) yield
                    while (true)
                    {
                        if (cacheBlock.Flush())
                        {
                            break;
                        }
                    }

                    cacheBlock.Vacate(ioRequestContext);

                    // TODO: Again, this plain "here you go" to the caller promotes leaks etc.
                    cacheBlock.ReleaseExclusiveLock();

                    // Cleanup?
                }
            }
        }
        private Task? m_CacheMaintenanceTask;
        private readonly object m_MaintenanceTaskLock = new();

        internal void OnBackgroundTasksTick()
        {
            InitiateCacheMaintenance(false);
        }

        private void InitiateCacheMaintenance(bool forced = true)
        {
            lock (m_MaintenanceTaskLock)
            {
                // TODO: Only do this if not terminating
                if (m_DisposingValue || m_DisposedValue)
                {
                    return;
                }

                if (m_CacheMaintenanceTask == null)
                {
                    m_CacheMaintenanceTask = Task.Run(() => PerformCacheMaintenance(forced));
                }
                else
                {
                    var status = m_CacheMaintenanceTask.Status;

                    if (status == TaskStatus.Running)
                    {
                        m_CacheMaintenanceTask = m_CacheMaintenanceTask.ContinueWith((t) => PerformCacheMaintenance(forced));
                    }
                    else
                    {
                        Debug.Assert(status < TaskStatus.Running);
                    }
                }
            }
        }
        private void WaitForCacheMaintenanceTask()
        {
            Task taskToWaitfor;

            lock (m_MaintenanceTaskLock)
            {
                if (m_CacheMaintenanceTask == null)
                {
                    return;
                }

                taskToWaitfor = m_CacheMaintenanceTask;
            }

            taskToWaitfor.Wait();
        }

        internal void UpdateDirtyPool(CacheBlock cacheBlock, bool insert)
        {
            lock (m_UsedBlockPoolLock)
            {
                if (insert)
                {
                    cacheBlock.UnlinkDirty();
                    m_DirtyBlockPoolAnchor.LinkNextDirty(cacheBlock);
                }
                else
                {
                    cacheBlock.UnlinkDirty();
                }
            }
        }

        /// <summary>
        /// Releases exclusively-locked block from usage.
        /// </summary>
        public void HandleUsedLockedBlockRelease(IoRequestContext context, CacheBlock block)
        {
            lock (m_UsedBlockPoolLock)
            {
                block.Unlink();
                block.UnlinkDirty();
            }

            block.AbortIO();
            block.Vacate(context);
            block.ReleaseExclusiveLock();

            RegisterUnusedBlock(block);
        }
    }
}
