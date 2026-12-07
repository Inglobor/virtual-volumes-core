using System.Diagnostics;

namespace WW.VV.Core
{
    /// <summary>
    /// Used to synchronize cache block load between actual loader and concurrent requestors.
    /// </summary>
    /// <remarks>
    /// Vast majority of methods here is only used from caller thread so thread safety is not relevant on some things.
    /// </remarks>
    // TODO This might use a revision
    public class CacheBlockLoadContext
    {
        public CacheBlock? Block { get; internal set; }

        public SharedLockTrackingContext? TrackingContext { get; private set; }

        private readonly object m_LockObject = new();
        private bool m_LoadComplete;

        private List<CacheBlockWaitToken>? m_WaitingOperations;

        /// <summary>
        /// Only call this from loader thread.
        /// </summary>
        public void Complete(IoRequestContext ioRequestContext, bool readResult)
        {
            lock (m_LockObject)
            {
                Debug.Assert(m_LoadComplete == false);

                m_LoadComplete = true;

                if (m_WaitingOperations != null)
                {
                    foreach (var waitingOp in m_WaitingOperations)
                    {
                        waitingOp.OnLoadComplete(ioRequestContext, TrackingContext);
                    }
                }
            }
        }

        // TODO: This internally expects callers handle it in a way it "cannot be complete" yet. That's not "awesome".
        public CacheBlockWaitToken? RegisterForReadLock(IoRequestContext ioRequestContext)
        {
            CacheBlockWaitToken token = ioRequestContext.AcquireCacheBlockWaitToken();

            lock (m_LockObject)
            {
                // Can the load be complete here? Maybe?
                Debug.Assert(m_LoadComplete == false);

                // Store the token for release once complete
                if (m_WaitingOperations == null)
                {
                    m_WaitingOperations = new List<CacheBlockWaitToken>();
                }

                m_WaitingOperations.Add(token);
            }

            return token;
        }

        /// <summary>
        /// Only call this from loader thread.
        /// </summary>
        public void Bind(IoRequestContext ioRequestContext, CacheBlock block)
        {
            SharedLockTrackingContext ctx = SharedLockTrackingContext.AcquireAndBind(ioRequestContext, block);

            TrackingContext = ctx;
            Block = block;
        }

        /// <summary>
        /// Only call this from loader thread.
        /// </summary>
        internal void Clear()
        {
            // This is being invoked when returning the context to cache, on the thread 
            // TODO: Pass ownership/move semantics?
            Block = null;
            TrackingContext = null;

            m_LoadComplete = false;
            m_WaitingOperations?.Clear();
        }
    }

    /// <summary>
    /// Serves as an adapter for either loaded or pending load cache blocks in file obejcts.
    /// </summary>
    public struct CacheBlockAdapter
    {
        public CacheBlockLoadContext? LoadContext { get; init; } = null;
        public CacheBlock? Block { get; init; } = null;

        public bool IsLoadPending => (LoadContext != null);
        public bool IsLoaded => (Block != null);

        public CacheBlockAdapter(CacheBlockLoadContext loadContext)
        {
            LoadContext = loadContext;
        }

        public CacheBlockAdapter(CacheBlock block)
        {
            Block = block;
        }
    }
}
