using WW.VV.Common.Paths;

namespace WW.VV.Core
{
    /// <summary>
    /// Lock context of a volume layout node.
    /// </summary>
    /// <remarks>
    /// The idea is I acquire those as I go down the hierarchy. I may need to create them as we go, a lot.
    /// </remarks>
    public class HierachyLockNodeContext : IDisposable
    {
        public HierachyLockNodeContext? ParentNode { get; private set; }
        public uint Depth { get; init; }
        public CanonicObjectName Name { get; init; }

        public ReaderWriterLockSlim Lock { get; private set; } = new ReaderWriterLockSlim();

        private readonly object m_LockObject = new();

        private readonly Dictionary<CanonicObjectName, HierachyLockNodeContext> m_Children = new();
        private bool disposedValue;

#if ALLOW_DEBUG_FEATURES
        private readonly HashSet<HierarchyLockAcquisitionContext> m_DbgContexts = new();
#endif

        /// <summary>
        /// Acquires lock. When calling this caller has to ensure the node is live.
        /// </summary>
        public HierarchyLockAcquisitionContext Acquire(IoRequestContext ioRequestContext, LockMode mode)
        {
            if (mode == LockMode.Read)
            {
                Lock.EnterReadLock();
            }
            else
            {
                Lock.EnterWriteLock();
            }

            // I own the lock now -> yield a token
            var context = ioRequestContext.PopHLockContext();
            
            context.Bind(this, mode);

#if ALLOW_DEBUG_FEATURES
            // Debug: Only allow this if and when needed, the stack trace is very expensive
            //context.DbgStack = Environment.StackTrace;

            lock (m_DbgContexts)
            {
                m_DbgContexts.Add(context);
            }
#endif

            return context;
        }

        private HierachyLockNodeContext()
        {
            ParentNode = null;
            Name = CanonicObjectName.Empty;
            Depth = 0;
        }
        public HierachyLockNodeContext(HierachyLockNodeContext parent, CanonicObjectName name, uint depth)
        {
            ParentNode = parent;
            Name = name;
            Depth = depth;
        }

        public static HierachyLockNodeContext CreateRoot()
        {
            return new();
        }

        public void Release(IoRequestContext ioRequestContext, HierarchyLockAcquisitionContext context)
        {
#if ALLOW_DEBUG_FEATURES
            lock (m_DbgContexts)
            {
                m_DbgContexts.Remove(context);
            }
#endif

            if (context.Mode == LockMode.Read)
            {
                Lock.ExitReadLock();
            }
            else
            {
                Lock.ExitWriteLock();
            }

            ioRequestContext.PushHLockContext(context);
        }

        public HierarchyLockAcquisitionContext GetSubLock(IoRequestContext ioRequestContext, CanonicObjectName name, LockMode mode)
        {
            HierachyLockNodeContext childContext;

            lock (m_LockObject)
            {
                if (m_Children.TryGetValue(name, out childContext!) == false)
                {
                    // TODO: Allocator, clearer ownership logic
                    CanonicObjectName clone = name.Clone();

                    m_Children[clone] = childContext = new HierachyLockNodeContext(this, clone, Depth + 1);
                }

                AddRef();
            }

            // I have child context which cannot be nuked by anything due to ref ownership

            var token = childContext.Acquire(ioRequestContext, mode);

            // Maybe, I don't know yet
            ReleaseRef();

            // I own the lock now -> yield a token
            return token;
        }

        /// <summary>
        /// Reference count to allow lifetime management. Zero refs = tell parent to probe removal.
        /// </summary>
        /// <exception cref="NotImplementedException"></exception>
        private static void ReleaseRef()
        {
//            throw new NotImplementedException();
        }

        private static void AddRef()
        {
//            throw new NotImplementedException();
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    ParentNode = null;

                    Lock.Dispose();
                    Lock = null!;

                    foreach (var child in m_Children)
                    {
                        child.Value.Dispose(disposing);
                    }

                    disposedValue = true;
                }
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~HierachyLockNodeContext()
        // {
        //     // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        //     Dispose(disposing: false);
        // }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}