using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Content.Perforce.Proxies.MetadataProxy.Services
{
    public class TickerService : IDisposable
    {
        private readonly Thread m_MaintenanceThread;
        private readonly TimeSpan m_StepOffset = TimeSpan.FromSeconds(5);
        private CancellationTokenSource m_CancellationTokenSource = new();

        public TickerService(ILogger<TickerService> logger)
        {
            m_MaintenanceThread = new Thread(MaintenanceThreadProc) { Name = "Maintenance thread; TODO replace this with some meaningful lightweight scheduler" };
            m_MaintenanceThread.Start();
        }

        private AutoResetEvent m_ThreadAlertEvent = new AutoResetEvent(false);

        public delegate void TickDelegate();
        public event TickDelegate Tick;

        private void MaintenanceThreadProc()
        {
            while (m_CancellationTokenSource.IsCancellationRequested == false)
            {
                DateTime iterationEnd = DateTime.UtcNow + m_StepOffset;

                PingMaintenanceTargets();

                TimeSpan remainingTime = (iterationEnd - DateTime.UtcNow);

                if (remainingTime > TimeSpan.Zero)
                {
                    m_ThreadAlertEvent.WaitOne(remainingTime);
                }
            }
        }
        private void PingMaintenanceTargets()
        {
            Tick?.Invoke();
        }

        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    m_CancellationTokenSource.Cancel();
                    m_ThreadAlertEvent.Set();

                    m_MaintenanceThread.Join();
                    m_ThreadAlertEvent.Dispose();
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~ResourceManager()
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
