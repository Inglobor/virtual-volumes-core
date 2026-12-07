using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Adapters.Common;
using WW.VV.Common;
using WW.VV.Core;

namespace WW.VV.Adapters.Raw
{
    public class VirtualVolume : WW.VV.Adapters.Common.IVirtualVolume
    {
        public string MountPath => throw new NotSupportedException();

        public IAdapterVolume Volume { get; set; }

        IVolume WW.VV.Adapters.Common.IVirtualVolume.Volume => Volume2;
        #warning what is this for??
        IVolume Volume2 => Volume as IVolume;


        public event WW.VV.Adapters.Common.IVirtualVolume.VolumeFailureDelegate Failure;

        private List<IDisposable> m_Disposables = new();

        private void OnAdapterFailure(string message)
        {
            Failure?.Invoke($"Inner volume failed: '{message}'");
        }

        public VirtualVolume(IAdapterVolume adapter, List<IDisposable>? disposables = null)
        {
            Volume = adapter;
            Volume2.VolumeFailure += OnAdapterFailure;

            if (disposables != null)
            {
                m_Disposables.AddRange(disposables);
            }
        }

        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    Volume2.VolumeFailure -= OnAdapterFailure;
                    Volume2?.Dispose();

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
    }
}
