namespace WW.VV.Content.Perforce.ContentServer
{
    public abstract class FileAccessContextBase: IFileContentProvider<StandardContentServerRequestContext>, IRefcountable, IDisposable
    {
        protected DateTime m_LastUsageTime = DateTime.MinValue;
        private static readonly TimeSpan s_ExpirationWindowLength = TimeSpan.FromSeconds(10);

        protected void ExtendExpiration()
        {
            // TODO: Use just ticks and/or some Interlocked?
            m_LastUsageTime = DateTime.UtcNow;
        }

        protected bool IsExpired(DateTime timestamp)
        {
            if (m_UnsafeBytesRead >= GetInstantFileSizeEstimate())
            {
                return (m_LastUsageTime < timestamp);
            }

            return (m_LastUsageTime.Add(s_ExpirationWindowLength) < timestamp);
        }

        /// <summary>
        /// Total bytes read in this instance. Manipulated in thread-unsafe manner. Used to optimize handle releases on objects which were read in full already.
        /// </summary>
        private ulong m_UnsafeBytesRead = 0;

        protected void OnContentBytesRead(uint bytesRead)
        {
            m_UnsafeBytesRead += bytesRead;
        }

        protected virtual ulong GetInstantFileSizeEstimate()
        {
            return ulong.MaxValue;
        }

        public abstract bool EnsureFileHandleWithRef(StandardContentServerRequestContext requestContext);
        public abstract bool EnsureContent(StandardContentServerRequestContext requestContext, ulong offset, ulong length);
        public abstract ReadResult Read(StandardContentServerRequestContext requestContext, byte[] buffer, ulong offset, ulong length, uint? minimalExpectedLength = null);
        public abstract ulong GetFileLength();

        /// <summary>
        /// Determines maintenance action necessity. This method should be fast as it may be called with lock held.
        /// </summary>
        public abstract MaintenanceAction CheckForMaintenance(bool terminalMaintenance);

        /// <summary>
        /// Obtains provider's usage token. This method has to be quick as it can be called in lock context.
        /// </summary>
        public abstract UsageToken GetToken();

        /// <summary>
        /// Flushes any dirty content on the provider.
        /// </summary>
        public abstract void Flush(StandardContentServerRequestContext requestContext, bool terminal);

        // TODO: Abstract refs to base
        private volatile int m_RefCount;

        public void ReleaseRef()
        {
            ExtendExpiration();
            Interlocked.Decrement(ref m_RefCount);
        }

        public void AddRef()
        {
            Interlocked.Increment(ref m_RefCount);
        }

        public int GetRefs()
        {
            return Interlocked.CompareExchange(ref m_RefCount, 0, 0);
        }

        // TODO: Disposal needs to be ref-safe!!
        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    //m_FileHandle?.Dispose();
                    //m_FileHandle = null;
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        ~FileAccessContextBase()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: false);
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }

    class FileAccessContextMaintenanceStub : FileAccessContextBase
    {
        public override MaintenanceAction CheckForMaintenance(bool terminalMaintenance)
        {
            return MaintenanceAction.None;
        }

        public override bool EnsureContent(StandardContentServerRequestContext requestContext, ulong offset, ulong length)
        {
            throw new NotImplementedException();
        }

        public override bool EnsureFileHandleWithRef(StandardContentServerRequestContext requestContext)
        {
            throw new NotImplementedException();
        }

        public override void Flush(StandardContentServerRequestContext requestContext, bool terminal)
        {
            throw new NotImplementedException();
        }

        public override ulong GetFileLength()
        {
            throw new NotImplementedException();
        }

        public override UsageToken GetToken()
        {
            throw new NotImplementedException();
        }

        public override ReadResult Read(StandardContentServerRequestContext requestContext, byte[] buffer, ulong offset, ulong length, uint? minimalExpectedLength = null)
        {
            throw new NotImplementedException();
        }

        private ManualResetEventSlim m_IoEvent = new(false);
        internal void Set()
        {
            m_IoEvent.Set();
        }

        internal void Wait()
        {
            m_IoEvent.Wait();
        }
    }
}