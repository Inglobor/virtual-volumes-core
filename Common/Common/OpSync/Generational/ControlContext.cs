using System.Diagnostics;

namespace WW.VV.Common.OpSync.Generational
{
    /// <summary>
    /// Synchronization context used to synchronize between operation pending on current thread/request and concurrent requestors.
    /// </summary>
    public class ControlContext<ResultType>
        where ResultType : class
    {
        /// <summary>
        /// Prototype of a conversion function - from result on current thread/request to result in waiting thread/request (e.g. handle clone).
        /// </summary>
        public delegate ResultType? HandleResultDelegate(ResultType? result);

        private readonly object m_LockObject = new();
        private uint m_CurrentVersion;

        /// <summary>
        /// Version of this operation. Callers must obtain the version while the control context is still valid, that is it must not be obtained from cached reference to the control block.
        /// </summary>
        public uint CurrentVersion
        {
            get
            {
                lock(m_LockObject)
                {
                    return m_CurrentVersion;
                }
            }
        }

        private List<Generic.WaitContext<ResultType>>? m_WaitingOperations;

        public struct Accessor
        {
            private readonly ControlContext<ResultType> m_Context;
            private readonly uint m_Version;

            internal Accessor(ControlContext<ResultType> context)
            {
                m_Context = context;
                m_Version = context.CurrentVersion;
            }

            public bool RegisterForWait(Generic.WaitContext<ResultType> token)
            {
                return m_Context.RegisterForWait(m_Version, token);
            }
        }

        public Accessor GetAccessor()
        {
            return new(this);
        }

        /// <summary>
        /// Completes internal tracking of the operation and notifies waiting contexts. The context is considered unusable with respect to "current" operation afterwards.
        /// </summary>
        /// <remarks>
        /// Only call this from the thread perfoming the operation.
        /// </remarks>
        public void Complete(HandleResultDelegate handler, ResultType result)
        {
            lock (m_LockObject)
            {
                if (m_WaitingOperations != null)
                {
                    foreach (var waitingOp in m_WaitingOperations)
                    {
                        waitingOp.OnComplete(handler(result));
                    }
                }
            }
        }

        /// <summary>
        /// Registers itself for wait for the operation.
        /// 
        /// Must not be called after the control context is completed by thread performing the operation being synchronized (as control context is considered unusable after completion).
        /// </summary>
        /// <remarks>
        /// Only call this from the thread desiring to wait for the operation.
        /// </remarks>
        private bool RegisterForWait(uint version, Generic.WaitContext<ResultType> token)
        {
            lock (m_LockObject)
            {
                if (version < m_CurrentVersion)
                {
                    return false;
                }

                // Store the token for release once complete
                if (m_WaitingOperations == null)
                {
                    m_WaitingOperations = new List<Generic.WaitContext<ResultType>>();
                }

                m_WaitingOperations.Add(token);
            }

            return true;
        }

        /// <summary>
        /// Clears the context for release into cache.
        /// </summary>
        /// <remarks>
        /// Only call this from the thread perfoming the operation.
        /// </remarks>
        public void Clear()
        {
            lock (m_LockObject)
            {
                m_CurrentVersion++;
                m_WaitingOperations?.Clear();
            }
        }
    }
}
