using System.Diagnostics;

namespace WW.VV.Common.OpSync.Generic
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

        public ResultType? PassThrough(ResultType? result)
        {
            return result;
        }

        private readonly object m_LockObject = new();
        private bool m_Complete;

        private List<WaitContext<ResultType>>? m_WaitingOperations;

        /// <summary>
        /// Completes internal tracking of the operation and notifies waiting contexts. The context is considered unusable with respect to "current" operation afterwards.
        /// </summary>
        /// <remarks>
        /// Only call this from the thread perfoming the operation.
        /// </remarks>
        public void Complete(Func<ResultType?, ResultType?> handler, ResultType? result)
        {
            lock (m_LockObject)
            {
                Debug.Assert(m_Complete == false);

                m_Complete = true;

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
        public void RegisterForWait(WaitContext<ResultType> token)
        {
            lock (m_LockObject)
            {
                // Can the load be complete here? Maybe?
                // No, as the caller shall ensure the CB is inaccessible following its completion
                Debug.Assert(m_Complete == false);

                // Store the token for release once complete
                if (m_WaitingOperations == null)
                {
                    m_WaitingOperations = new List<WaitContext<ResultType>>();
                }

                m_WaitingOperations.Add(token);
            }
        }

        /// <summary>
        /// Clears the context for release into cache.
        /// </summary>
        /// <remarks>
        /// Only call this from the thread perfoming the operation.
        /// </remarks>
        public void Clear()
        {
            m_Complete = false;
            m_WaitingOperations?.Clear();
        }
    }
}
