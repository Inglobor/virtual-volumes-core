using System.Diagnostics;
using System.Text;

namespace WW.VV.Common.OpSync.Generic
{
    /// <summary>
    /// Wait context used to synchronize with operation pending on another request/thread, with possibilty to obtain custom result upon operation completion (e.g. handle clone etc.).
    /// </summary>
    public class WaitContext<ResultType> : IDisposable
        where ResultType : class
    {
        private readonly ManualResetEventSlim m_WaitEvent = new(false);

        private object LockObject => this;

        private bool m_Completed;
        private bool m_DisposedValue;
        private ResultType? m_Result;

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
        internal void OnComplete(ResultType? result)
        {
            // TODO: This should be done in lock/interlocked
            Debug.Assert(m_Result == null);
            Debug.Assert(m_Completed == false);

            m_Result = result;

            lock (LockObject)
            {
                m_Completed = true;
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
                if (m_Completed)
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

        /// <summary>
        /// Clears the context post-usage.
        /// </summary>
        private void Clear()
        {
            Debug.Assert(m_Result == null, "The result has to be fetched prior release.");

            this.m_Result = null;
            m_Completed = false;

            // TODO: What is the cost of this? Does it make sense to keep external flag around? There's `IsSet` property.
            m_WaitEvent.Reset();
        }

        public void OnReleased()
        {
            Clear();
        }
        public void OnAcquired()
        {
            Debug.Assert(m_Result == null);
            Debug.Assert(m_Completed == false);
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
