using Microsoft.Extensions.Options;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Hosting.Server.Services
{
    public class ImageCacheService : IDisposable, IAsyncDisposable
    {
        private readonly ILogger m_Logger;

        private IUnbufferedDiskContentCache2 m_Cache;

        public IUnbufferedDiskContentCache2 Cache => m_Cache;

        private readonly ServerSettings m_Settings;

        private readonly TickerService m_TickerService;

        private readonly TimeSpan m_MaintenanceSpan = TimeSpan.FromHours(1);
        private DateTime m_NextMaintenanceTime = DateTime.MinValue;

        public ImageCacheService(ILogger<ImageCacheService> logger, IOptions<ServerSettings> settings, TickerService tickerService)
        {
            m_Logger = logger;

            m_Settings = settings.Value;

            if (m_Settings.P4ImageCacheRoot == null)
            {
                throw new InvalidOperationException("P4 image cache path is not set, but service is being constructed");
            }

            m_Cache = UnbufferedDiskContentCache2.Deserialize(m_Settings.P4ImageCacheRoot, m_Logger) ?? UnbufferedDiskContentCache2.CreateNew(m_Settings.P4ImageCacheRoot, m_Logger);

            m_TickerService = tickerService;
            m_TickerService.Tick += Tick;
        }

        private void Tick()
        {
            // TODO: This should have termination protection

            m_Logger.LogTrace("Ticking image cache service...");

            if (m_NextMaintenanceTime >= DateTime.UtcNow)
            {
                return;
            }

            m_Logger.LogInformation("Starting image cache service maintenance");
            m_Cache.DoMaintenance();
            m_Logger.LogInformation("Image cache service maintenance completed");

            m_NextMaintenanceTime = DateTime.UtcNow.Add(m_MaintenanceSpan);
        }

        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    m_Cache.Dispose();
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
            m_Logger.LogInformation("Disposing '{Name}'", nameof(TickerService));

            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);

            return default;
        }
    }
}
