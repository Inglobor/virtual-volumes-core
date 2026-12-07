using Microsoft.Extensions.Logging;

using System.Diagnostics;

using WW.VV.Core.Stores;

namespace WW.VV.Core
{
    /// <summary>
    /// Actual cache block.
    /// </summary>
    public class CacheBlock
    {
        public CacheBlock(Cache manager = null)
        {
            m_Manager = manager;

            ID = Interlocked.Increment(ref nextID);
        }

        public static int nextID = 0;
        public int ID;

        public const uint FixedSize = 4096;

        public byte[] Bytes { get; init; } = new byte[FixedSize];
        public uint ValidBytes { get; set; }
        public ulong Offset { get; set; }

        public FrameContext? Context
        {
            get
            {
                lock (SerializationLock)
                {
                    return m_TargetFrame;
                }
            }
        }

        internal static CacheBlock CreateAnchor()
        {
            CacheBlock block = new() { Bytes = null!, m_LockCount = ExclusiveLockCount };

            block.Next = block.Previous = block;
            block.DirtyNext = block.DirtyPrevious = block;

            return block;
        }

        /// <summary>
        /// "Next" link entry for general chains (LRU, free blocks).
        /// </summary>
        internal CacheBlock? Next;
        /// <summary>
        /// "Previous" link entry for general chains (LRU, free blocks).
        /// </summary>
        internal CacheBlock? Previous;

        /// <summary>
        /// "Next" link entry for dirty chain.
        /// </summary>
        internal CacheBlock? DirtyNext;
        /// <summary>
        /// "Previous" link entry for dirty chain.
        /// </summary>
        internal CacheBlock? DirtyPrevious;

        /// <summary>
        /// Links a block next to this one.
        /// </summary>
        internal void LinkNext(CacheBlock block)
        {
            block.Next = Next;
            Next!.Previous = block;

            Next = block;
            block.Previous = this;
        }
        internal void LinkNextDirty(CacheBlock block)
        {
            block.DirtyNext = DirtyNext;
            DirtyNext!.DirtyPrevious = block;

            DirtyNext = block;
            block.DirtyPrevious = this;
        }

        internal CacheBlock UnlinkPrevious()
        {
            CacheBlock previous = Previous!;

            previous.Previous!.Next = this;
            Previous = previous.Previous;

            previous.Next = null;
            previous.Previous = null;

            return previous;
        }
        public void Unlink()
        {
            Previous!.Next = Next;
            Next!.Previous = Previous;

            Previous = null;
            Next = null;
        }
        public void UnlinkDirty()
        {
            if (DirtyPrevious == null)
            {
                Debug.Assert(DirtyNext == null);

                return;
            }

            if (DirtyNext == null)
            {
                Debug.Assert(DirtyPrevious == null);

                return;
            }

            DirtyPrevious.DirtyNext = DirtyNext;
            DirtyNext.DirtyPrevious = DirtyPrevious;

            DirtyPrevious = null;
            DirtyNext = null;
        }

        //private readonly object m_LockObject = new();
        /// <summary>
        /// Lock object used for general access to block content.
        /// </summary>
        // TODO: There is another logically different lock defined in the instance, currently sharing the lock target. To be checked/clarified, might or might not be necessary.
        private object LockObject => this;

        private uint m_LockCount;
        private const uint ExclusiveLockCount = 0x80000000;

        public bool TryAcquireReadLock()
        {
            lock (LockObject)
            {
                if (m_LockCount == ExclusiveLockCount)
                {
                    return false;
                }

                m_LockCount++;

                return true;
            }
        }

        public bool TryAcquireExclusiveLock()
        {
            lock (LockObject)
            {
                if (m_LockCount != 0)
                {
                    return false;
                }

                m_LockCount = ExclusiveLockCount;

                return true;
            }
        }
        internal void ReleaseShareableLock()
        {
            lock (LockObject)
            {
                Debug.Assert((m_LockCount != ExclusiveLockCount) && (m_LockCount > 0));

                m_LockCount--;
            }
        }

        public void ReleaseExclusiveLock()
        {
            lock (LockObject)
            {
                Debug.Assert(m_LockCount == ExclusiveLockCount);

                m_LockCount = 0;
            }
        }

        private ICacheBlockOwner m_Owner;

        public ICacheBlockOwner Owner => m_Owner;

        public void BindOwner(ICacheBlockOwner owner, BlockFlushMode flushMode)
        {
            // TODO: locks
            Dbg_AddHistoryEvent("Entering BindOwner");

            lock (LockObject)
            {
                m_Owner = owner;
                m_FlushMode = flushMode;

                Debug.Assert(m_LastFlushedVersion == m_ContentVersion);

                Dbg_AddHistoryEvent("BindOwner done");
            }
        }

        private BlockFlushMode m_FlushMode;

        /// <summary>
        /// Ensures current version of the block content gets flushed to underlying store.
        /// </summary>
        internal bool Flush()
        {
            Dbg_AddHistoryEvent("Entering Flush");

            // This is the version of the content as of entry -> the version I want to ensure flush for
            uint targetVersion;
            bool doFlush = false, doSynchronize = false, cannotFlush = false;
            ICacheBlockOwner? owner = null;

            lock (LockObject)
            {
                targetVersion = m_ContentVersion;

                Debug.Assert(m_ContentVersion >= m_LastFlushedVersion);

                if (m_ContentVersion == m_LastFlushedVersion)
                {
                    // Flushed apparently
                    Dbg_AddHistoryEvent("Flush completed (1) - no changes");

                    return true;
                }

                if (m_TargetFrame == null)
                {
                    // Not bound to frame yet
                    // TODO This should not be frame-specific you know
                    cannotFlush = true;

                    //return false;
                }
                else if (m_FlushMode == BlockFlushMode.DoFlush)
                {
                    m_FlushMode = BlockFlushMode.FlushInProgress;
                    doFlush = true;
                    owner = m_Owner;

                    Debug.Assert(m_TargetFrame != null);
                }
                else if (m_FlushMode == BlockFlushMode.FlushInProgress)
                {
                    doSynchronize = true;
                }
                else
                {
                    Debug.Assert(false);
                }
            }

            if (cannotFlush)
            {
                m_Manager.UpdateDirtyPool(this, true);
                Dbg_AddHistoryEvent("Flush completed (2) - cannot flush");

                return false;
            }

            if (doFlush)
            {
                bool flushResult = owner!.Flush(this);

                if (flushResult == false)
                {
                    // Failed for whatever reason
                    lock (LockObject)
                    {
                        m_FlushMode = BlockFlushMode.DoFlush;
                    }

                    m_Manager.UpdateDirtyPool(this, true);
                    Dbg_AddHistoryEvent("Flush completed (3) - flush failed");

                    return false;
                }

                bool requeue = false;

                lock (LockObject)
                {
                    m_LastFlushedVersion = targetVersion;

                    if (m_ContentVersion == targetVersion)
                    {
                        m_FlushMode = BlockFlushMode.None;
                        m_TargetFrame = null;
                    }
                    else
                    {
                        m_FlushMode = BlockFlushMode.DoFlush;
                        requeue = true;
                    }
                }

                if (requeue)
                {
                    m_Manager.UpdateDirtyPool(this, true);
                }

                Dbg_AddHistoryEvent("Flush completed (4) - flush possibly done");

                return true;
            }
            else if (doSynchronize)
            {
                // Synchronize with pending flush and "wait for 'targetVersion' to get dumped"
                while (true)
                {
                    lock (LockObject)
                    {
                        if (m_LastFlushedVersion >= targetVersion)
                        {
                            Dbg_AddHistoryEvent("Flush completed (5) - sync done");

                            return true;
                        }

#warning TODO: This is wrong, the flush may be flushing older version and there may not be another flush being activated to match my request. The same applies to cases where flush fails and needs to be retried ~ I need to fail/...
                        Debug.Assert(m_FlushMode== BlockFlushMode.FlushInProgress);
                    }

                    // TODO: "Better" of course :)
                    Thread.Yield();
                }
            }
            else
            {
                Debug.Assert(false);
            }

            Dbg_AddHistoryEvent("Flush completed (6) - flush done");

            return true;
        }

        public void AbortIO()
        {
            Dbg_AddHistoryEvent("Entering AbortIO");

            lock (LockObject)
            {
                Debug.Assert(m_FlushMode != BlockFlushMode.Undefined, "Attempting to abort IO on cache block with undefined flush status");

                if (m_FlushMode != BlockFlushMode.DoFlush)
                {
                    Dbg_AddHistoryEvent("Skipping AbortIO - flush not necessary");

                    return;
                }

                // TODO: Locks
                m_FlushMode = BlockFlushMode.None;
                m_TargetFrame = null;

                ++m_ContentVersion;
                m_LastFlushedVersion = m_ContentVersion;

                Dbg_AddHistoryEvent("AbortIO completed");
            }
        }

        // TODO: "OnFlushed"

        public void Vacate(IoRequestContext? ioRequestContext)
        {
            // TODO: locks
            Dbg_AddHistoryEvent("Entering Vacate");

            m_Owner?.Vacate(ioRequestContext, this);

            lock (LockObject)
            {
                Debug.Assert(m_LastFlushedVersion == m_ContentVersion);

                m_Owner = null;

                m_FlushMode = BlockFlushMode.Undefined;
                m_TargetFrame = null;

                Dbg_AddHistoryEvent("Vacate completed");
            }
        }

        /// <summary>
        /// Current version of the content.
        /// </summary>
        private uint m_ContentVersion;
        /// <summary>
        /// Last version which got flushed successfully.
        /// </summary>
        private uint m_LastFlushedVersion;

        public void TmpHandleWrite()
        {
            Dbg_AddHistoryEvent("Entering TmpHandleWrite");

            lock (LockObject)
            {
                m_ContentVersion++;
                m_FlushMode = BlockFlushMode.DoFlush;

                Dbg_AddHistoryEvent("TmpHandleWrite completed");
            }
        }

        //private readonly object m_SerializationLock = new();

        /// <summary>
        /// Represents lock object used for serialization.
        /// </summary>
        private object SerializationLock => this;

        public bool NeedsFlush2
        {
            get
            {
                lock (LockObject)
                {
                    return (m_ContentVersion > m_LastFlushedVersion);
                }
            }
        }

        public bool Flushed
        {
            get
            {
                lock (LockObject)
                {
                    return (m_FlushMode == BlockFlushMode.None);
                }
            }
        }
        public bool Flushed2
        {
            get
            {
                lock (LockObject)
                {
                    return (m_ContentVersion == m_LastFlushedVersion);
                }
            }
        }

        private Stores.FrameContext? m_TargetFrame;

        enum SerializationOpType
        {
            None,
            Serialize,
            Remove
        }

        private SerializationOpType m_SerializationOpType;
        private Cache m_Manager;


        /// <summary>
        /// Registers the object for serialization within current storage frame as the object is about to get changed and the change shall be part of the frame.
        /// </summary>
        /// <remarks>
        /// This can only be called when owning block's shared lock or higher.
        /// </remarks>
        public bool RegisterForSerialization(IoRequestContext context)
        {
            Dbg_AddHistoryEvent("Entering RegisterForSerialization");

            Debug.Assert(context.SC != null);

            Stores.FrameContext? targetContext = null, currentContext;

            lock (SerializationLock)
            {
                if (m_TargetFrame == null)
                {
                    m_TargetFrame = context.SC.FrameContext;
                    m_SerializationOpType = SerializationOpType.Serialize;
                }
                else if (object.ReferenceEquals(m_TargetFrame, context.SC.FrameContext))
                {
                    m_SerializationOpType = SerializationOpType.Serialize;
                }
                else
                {
                    // Serialization pending for older frame -> I need to wait for it to complete and _then_ mark.
                    targetContext = m_TargetFrame;
                }

                currentContext = m_TargetFrame;
            }

#warning TODO: Since the call site for this method follows location invoking method below ("SynchronizeToFrame") is it actually possible that there would be _another_ context here still?

            if (targetContext == null)
            {
                currentContext.RegisterContentChange(this, m_Owner.FileID, m_Owner.AsSerializable);
                Dbg_AddHistoryEvent("RegisterForSerialization completed (1) - registered");

                return true;
            }

            targetContext.WaitForPendingIO();

            if (targetContext.WaitForBlockSerialization(this) == false)
            {
                context.Logger.LogError("Failed to wait for block synchronization for cache block {ID}", ID);

                return false;
            }

            // Now finally I can mark this object for serialization in current frame as well
            lock (SerializationLock)
            {
                m_TargetFrame = context.SC.FrameContext;
                m_SerializationOpType = SerializationOpType.Serialize;
            }

            context.SC.FrameContext.RegisterContentChange(this, m_Owner.FileID, m_Owner.AsSerializable);

            Dbg_AddHistoryEvent("RegisterForSerialization completed (2) - registered after wait");

            return true;
        }

        public void UnregisterFromSerialization(IoRequestContext context)
        {
            if (SynchronizeToFrame(context) == false)
            {
                // This would be unexpected perhaps? Or ignorable, as the block should not be registered for serialization in current frame if it isn't synchronized to current frame already
                context.Logger.LogCritical("Failed to synchronize to frame when unregistering from serialization: target frame is {TargetFrameID} while current frame is {CurrentFrameID}", m_TargetFrame?.ID, context.SC.FrameContext.ID);

                return;
            }

            Debug.Assert(context.SC != null);

            Stores.FrameContext? currentContext;

            lock (SerializationLock)
            {
                if (m_TargetFrame == null)
                {
                    // Not marked for serialization -> nothing to be done
                    return;
                }
                else if (object.ReferenceEquals(m_TargetFrame, context.SC.FrameContext))
                {
                }
                else
                {
                    // Serialization pending for older frame -> I need to wait for it to complete and _then_ mark.
                    context.Logger.LogCritical("Unregistering block from serialization and its target frame does not match context frame. Target frame is {TargetFrameId}, context frame id {ContextFrameId}; version {Version}, last flush {FlushVersion}, mode {Mode}", m_TargetFrame.ID, context.SC.FrameContext.ID, this.m_ContentVersion, m_LastFlushedVersion, m_FlushMode);

                    // Naughty, maybe this will be enough for a flush though
                    Thread.Sleep(5000);

                    Debug.Assert(false, $"This should not happen per the '{nameof(SynchronizeToFrame)}'");

                    return;
                }

                currentContext = m_TargetFrame;
            }

            currentContext.UnregisterContentChange(this, m_Owner.FileID, m_Owner.AsSerializable);
        }

        /// <summary>
        /// Synchronizes contents of the cache block for current frame. That means, if there are changes in the block pending for earlier frame the block needs to be flushed synchronously.
        /// </summary>
        /// <remarks>
        /// This can only be called when owning block's shared lock or higher.
        /// </remarks>
        public bool SynchronizeToFrame(IoRequestContext context)
        {
            Stores.FrameContext? currentFrame = null;

            lock (SerializationLock)
            {
                if (m_TargetFrame == null)
                {
                    // Nothing to sync to
                    return true;
                }
                else if (object.ReferenceEquals(m_TargetFrame, context.SC.FrameContext))
                {
                    // In sync already
                    return true;
                }

                currentFrame = m_TargetFrame;
            }

            currentFrame.WaitForPendingIO();

            // The frame was listed as "current" for this block in terms of IO -> it had to know about the block at least back then. Might not be aware of it now anymore though.
            return currentFrame.WaitForBlockSerialization(this);
        }

        public ulong Version => m_ContentVersion;

        private void Dbg_AddHistoryEvent(string? message = null)
        {
#if VV_CORE_CACHE_BLOCK_HISTORY
            lock (m_History)
            {
                m_History[m_HistoryIndex] = new() { Message = message, Frame = m_TargetFrame, Owner = m_Owner, Version = m_ContentVersion };
                m_HistoryIndex = (m_HistoryIndex + 1) % m_History.Length;
            }
        }

        private Dbg_HistoryEvent[] m_History = new Dbg_HistoryEvent[64];
        private int m_HistoryIndex = 0;
#else
        }
#endif
    }

    struct Dbg_HistoryEvent
    {
        public ulong Version { get; set; }
        public Stores.FrameContext? Frame { get; set; }
        public ICacheBlockOwner? Owner { get; set; }
        public string? Message { get; set; }
    }
}
