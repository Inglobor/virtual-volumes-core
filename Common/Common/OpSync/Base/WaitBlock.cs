using System.Diagnostics;
using System.Text;

namespace WW.VV.Common.OpSync.Base
{
    /// <summary>
    /// This is a token for read access to a cache block after it's loaded.
    /// </summary>
    public class WaitBlock : IDisposable
    {
        private readonly ManualResetEventSlim m_WaitEvent = new ManualResetEventSlim(false);

        /// <summary>
        /// Obtains ownership of shared lock tracking context captured in token.
        /// Don't call this if the IO operation failed (and the SLTC is invalid).
        /// </summary>
        //public SharedLockTrackingContext GetContext()
        //{
        //    Debug.Assert(TrackingContext != null);

        //    var context = this.TrackingContext;

        //    this.TrackingContext = null;

        //    return context;
        //}

        private object LockObject => this;
        private bool m_Completed;
        private bool m_DisposedValue;

        /// <summary>
        /// Called from loader when load completes. Expected to only be called once.
        /// </summary>
        internal void OnLoadComplete(/*IoRequestContext ioRequestContext, SharedLockTrackingContext? trackingContext*/)
        {
            //            Debug.Assert(TrackingContext == null);
            Debug.Assert(m_Completed == false);

            //if (trackingContext != null)
            //{
            //    // TODO: IS it guaranteed the load context is still valid? Per "OnLoadComplete" call time perhaps? Clarify and put in method comment.

            //    bool acquired = trackingContext.Block.TryAcquireReadLock();

            //    Debug.Assert(acquired);
            //    Debug.Assert(TrackingContext == null);

            //    TrackingContext = SharedLockTrackingContext.AcquireAndBind(ioRequestContext, trackingContext.Block);
            //}

            // TODO proper lock usage
            lock (LockObject)
            {
                m_Completed = true;
            }

            m_WaitEvent.Set();
        }

        // TODO Make volatile and remove locks around it.
        //public SharedLockTrackingContext? TrackingContext { get; private set; }

        private ManualResetEventSlim GetWaitEvent()
        {
            //            m_WaitEvent = new ManualResetEventSlim(false);

            return m_WaitEvent;
        }

        public bool WaitForBlockLoad()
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
                return true; //(TrackingContext != null);
            }
        }

        /// <summary>
        /// Clears the block post-usage.
        /// </summary>
        private void Clear()
        {
            //Debug.Assert(TrackingContext == null);

            //this.TrackingContext = null;
            m_Completed = false;

            // TODO What is the cost of this? Does it make sense to keep external flag around? There's `IsSet` property.
            m_WaitEvent.Reset();
        }
        internal void OnReleased()
        {
            Clear();
        }
        internal void OnAcquired()
        {
            // Debug.Assert(TrackingContext == null);
            Debug.Assert(m_Completed == false);
            Debug.Assert(m_WaitEvent.IsSet == false);
        }
        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    m_WaitEvent.Dispose();
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                m_DisposedValue = true;
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~CacheBlockWaitToken()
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
