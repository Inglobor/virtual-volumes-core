using System.Diagnostics;

namespace WW.VV.Common.OpSync.Generic2
{
    public interface IResultHandler<ResultType>
        where ResultType : class
    {
        ResultType? Handle(ResultType? result);
    }

    /// <summary>
    /// Synchronization context used to synchronize between operation pending on current thread/request and concurrent requestors.
    /// </summary>
    public class ControlContext<ResultType> : IDisposable, IResultHandler<ResultType>
        where ResultType : class
    {
        ResultType? IResultHandler<ResultType>.Handle(ResultType? result)
        {
            return result;
        }

        private readonly ManualResetEventSlim m_WaitEvent = new(false);
        private bool m_DisposedValue;

        private readonly object m_LockObject = new();
        private object LockObject => m_LockObject;

        private bool m_Complete;
        private List<ControlContext<ResultType>>? m_WaitingOperations;
        private ResultType? m_Result;

        /// <summary>
        /// Completes internal tracking of the operation and notifies waiting contexts. The context is considered unusable with respect to "current" operation afterwards.
        /// </summary>
        /// <remarks>
        /// Only call this from the thread perfoming the operation.
        /// </remarks>
        public void Complete(ResultType? result = null)
        {
            Complete(this, result);
        }

        /// <summary>
        /// Completes internal tracking of the operation and notifies waiting contexts. The context is considered unusable with respect to "current" operation afterwards.
        /// </summary>
        /// <remarks>
        /// Only call this from the thread perfoming the operation.
        /// </remarks>
        public void Complete(IResultHandler<ResultType> handler, ResultType? result)
        {
            lock (LockObject)
            {
                Debug.Assert(m_Complete == false);

                m_Complete = true;

                if (m_WaitingOperations != null)
                {
                    foreach (var waitingOp in m_WaitingOperations)
                    {
                        waitingOp.OnComplete(handler.Handle(result));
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
        public void RegisterForWait(ControlContext<ResultType> waitingContext)
        {
            lock (LockObject)
            {
                // Can the load be complete here? Maybe?
                // No, as the caller shall ensure the CB is inaccessible following its completion
                Debug.Assert(m_Complete == false);

                // Store the token for release once complete
                if (m_WaitingOperations == null)
                {
                    m_WaitingOperations = new List<ControlContext<ResultType>>();
                }

                m_WaitingOperations.Add(waitingContext);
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
            // TODO: What is the cost of this? Does it make sense to keep external flag around? There's `IsSet` property.
            m_WaitingOperations?.Clear();

            Debug.Assert(m_Result == null, "The result has to be fetched prior release.");

            this.m_Result = null;

            // TODO: What is the cost of this? Does it make sense to keep external flag around? There's `IsSet` property.
            m_WaitEvent.Reset();
        }

        /// <summary>
        /// Obtains ownership of operation result bound to this wait context.
        /// </summary>
        public ResultType? FetchResult()
        {
            // TODO: This should be done in lock/interlocked
            var result = this.m_Result;

            this.m_Result = null;

            return result;
        }

        /// <summary>
        /// Called from control block when operation completes. Expected to be called just once.
        /// </summary>
        private void OnComplete(ResultType? result)
        {
            // TODO: This should be done in lock/interlocked
            Debug.Assert(m_Result == null);
            Debug.Assert(m_Complete == false);

            m_Result = result;

            lock (LockObject)
            {
                m_Complete = true;
            }

            m_WaitEvent.Set();
        }

        /// <summary>
        /// Waits for operation to complete.
        /// </summary>
        /// <returns>True iff operation was complete already.</returns>
        // TODO: The return value does not make much sense as-is
        public bool Wait()
        {
            lock (LockObject)
            {
                if (m_Complete)
                {
                    return true;
                }
            }

            m_WaitEvent.Wait();

            lock (LockObject)
            {
                return false;
            }
        }

        public void OnReleased()
        {
            Clear();
        }
        public void OnAcquired()
        {
            Debug.Assert(m_Result == null);
            Debug.Assert(m_Complete == false);
            Debug.Assert(m_WaitEvent.IsSet == false);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    m_WaitEvent.Dispose();
                }

                m_DisposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
