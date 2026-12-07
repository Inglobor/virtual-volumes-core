using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common.Serialization.Json;
using Microsoft.Extensions.Logging;
using System.CodeDom;
using WW.VV.Common;


namespace WW.VV.Adapters.Remote
{
    public class VirtualVolume : WW.VV.Adapters.Common.IVirtualVolume
    {
        public string MountPath => Configuration.Host.MountPath;

        public IVolume Volume => throw new NotImplementedException();

        // public Core.Volume Volume { get; set; }

        public event WW.VV.Adapters.Common.IVirtualVolume.VolumeFailureDelegate Failure;

        private List<IDisposable> m_Disposables = new();

        private readonly Core.Common.Configuration.MountConfiguration m_Configuration;
        private readonly Uri m_ServerUri;

        // TODO: This should be guaranteed immutable/readonly/clone/...
        public Core.Common.Configuration.MountConfiguration Configuration => m_Configuration;

        // If set, the volume lifetime is bound to adapter lifetime
        private readonly bool m_Transient;
        private readonly string? m_ClientTag;
        private readonly IEnumerable<DerivedTypeSet>? m_DerivedTypes;
        private readonly ILogger m_Logger;

        public TimeSpan? HttpTimeout { get; set; }

        private void OnAdapterFailure(string message)
        {
            Failure?.Invoke($"Inner volume failed: '{message}'");
        }

        public VirtualVolume(ILogger logger, Uri serverUri, Core.Common.Configuration.MountConfiguration configuration, bool transient = true, List<IDisposable>? disposables = null, IEnumerable<DerivedTypeSet>? derivedTypes = null, string? clientTag = null)
        {
            m_Logger = logger;

            m_Configuration = configuration;
            m_ServerUri = serverUri;
            m_Transient = transient;
            m_ClientTag = clientTag;

            m_DerivedTypes = derivedTypes;

            // TODO: Create timer/thread/... to keep poking the mount
            //Volume = adapter;
            //Volume.VolumeFailure += OnAdapterFailure;

            if (disposables != null)
            {
                m_Disposables.AddRange(disposables);
            }

            CreateVolume(derivedTypes);
        }

        public VirtualVolume(ILogger logger, Uri serverUri, string token, Core.Common.Configuration.MountConfiguration configuration, string clientTag)
        {
            m_Logger = logger;

            m_Configuration = configuration;
            m_ServerUri = serverUri;
            m_Transient = false;

            m_ClientTag = clientTag;

            //m_DerivedTypes = derivedTypes;

            //// TODO: Create timer/thread/... to keep poking the mount
            ////Volume = adapter;
            ////Volume.VolumeFailure += OnAdapterFailure;

            //if (disposables != null)
            //{
            //    m_Disposables.AddRange(disposables);
            //}

            m_VolumeToken = token;
        }

        private bool disposedValue;
        private string m_VolumeToken;

        internal string Token => m_VolumeToken;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    //Volume.VolumeFailure -= OnAdapterFailure;
                    //Volume?.Dispose();
                    if (m_Transient)
                    {
                        UnmountVolume();
                    }

                    foreach (var  disposable in m_Disposables)
                    {
                        disposable.Dispose();
                    }
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
        }

        private void UnmountVolume()
        {
            ServerHttpInteropAdapter.UnmountVolume(m_VolumeToken, m_ServerUri, m_DerivedTypes, HttpTimeout, m_Logger);
        }

        public void Unmount()
        {
            UnmountVolume();
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~VirtualVolume()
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

        private void CreateVolume(IEnumerable<DerivedTypeSet>? derivedTypes)
        {
            m_VolumeToken = ServerHttpInteropAdapter.CreateVolume(m_DerivedTypes, m_Configuration, m_ServerUri, m_ClientTag, HttpTimeout, m_Logger);
        }

        public void SyncWorkspace(uint revision)
        {
            ServerHttpInteropAdapter.SyncWorkspace(m_VolumeToken, m_ServerUri, revision, HttpTimeout, m_Logger);
        }
    }
}
