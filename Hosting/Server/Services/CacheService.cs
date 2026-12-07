using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Hosting.Server.Services
{
    public class CacheService : IDisposable, IAsyncDisposable
    {
        private readonly ILogger m_Logger;

        private Core.Cache m_Cache;

        public Core.Cache Cache => m_Cache;

        public CacheService(ILogger<CacheService> logger)
        {
            m_Logger = logger;

            m_Cache = new(new WW.VV.Common.Configuration.Cache() { BlockCount = 256 * 1024 }, logger);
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
