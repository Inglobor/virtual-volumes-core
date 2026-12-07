using Microsoft.AspNetCore.Razor.TagHelpers;

using WW.VV.Adapters.Common;
using WW.VV.Api.Factories;
using WW.VV.Common;
using WW.VV.Core;
using WW.VV.Hosting.Common;

namespace WW.VV.Hosting.Server.Services.VolumeManagement
{
    /// <summary>
    /// Represents context established to manage locally mounted volume.
    /// </summary>
    class VolumeContext : IDisposable
    {
        private readonly Adapters.Common.IVirtualVolume m_Volume;
        private readonly IVolumeLifetime m_Lifetime;

        private readonly DateTime m_MountTime = DateTime.UtcNow;

        private readonly string? m_ClientTag;
        private readonly Core.Common.Configuration.MountConfiguration m_Configuration;

        public string? Tag => m_ClientTag;

        public IVolume Volume => m_Volume.Volume;
        public IVolumeLifetime Lifetime => m_Lifetime;
        public Core.Common.Configuration.MountConfiguration Configuration => m_Configuration;

        public VolumeContext(Adapters.Common.IVirtualVolume volume, string? clientTag, Core.Common.Configuration.MountConfiguration configuration, IVolumeLifetime mountMode)
        {
            m_Lifetime = mountMode;
            m_Volume = volume;

            m_ClientTag = clientTag;
            m_Configuration = configuration;
        }

        internal VolumeInfo GetInfo()
        {
            return new()
            {
                MountPath = m_Volume.MountPath
            };
        }

        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    m_Volume.Dispose();
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~VolumeContext()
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
