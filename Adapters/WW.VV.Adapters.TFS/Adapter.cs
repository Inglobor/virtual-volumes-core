using Microsoft.Extensions.Logging;

using System.Runtime.InteropServices;

using WW.VV.Common.Paths;
using WW.VV.Core;

namespace WW.VV.Adapters.TFS
{
    // Note: This is Windows-only, obviously!
    // TODO: Add some sort of "this really is for Windows, this file is Windows-only etc."
    public class Adapter : WW.VV.Adapters.Common.AdapterBase
    {
#warning TODO: The wrapper should own the adapter, not the volume itself.
        private Volume? m_Volume;
        private IObjectNameProvider m_ObjectNameProvider;

        public void WaitForInit()
        {
            while (true)
            {
                int res = DbgTmpGetVolumeInformation(out string _);

                if (res == 0)
                {
                    return;
                }

                if (res == 995)
                {
                    Thread.Yield();
                }
                else
                {
                    System.Diagnostics.Debugger.Break();
                }
            }
        }

        protected int DbgTmpGetVolumeInformation(out string name)
        {
            System.Text.StringBuilder nameBuf = new(256), fsNameBuf = new(256);
            string rootName = m_ContentRoot + "\\";

            if (NativeMethods.GetVolumeInformation(rootName, nameBuf, nameBuf.Capacity, out uint _, out _, out _, fsNameBuf, fsNameBuf.Capacity))
            {
                name = nameBuf.ToString();

                return 0;
            }

            name = "?";

            return Marshal.GetLastWin32Error();
        }

        private readonly string m_ContentRoot;

        public string MountPath => m_ContentRoot;


        public Adapter(string contentRoot, Volume volume, IObjectNameProvider objectNameProvider/*, object? tag = null*/)
        {
            System.Diagnostics.Debug.Assert(contentRoot != null);

            m_ContentRoot = contentRoot;
            m_Volume = volume;
            m_Volume.VolumeFailure += OnVolumeFailure;

            m_ObjectNameProvider = objectNameProvider;

            // TODO: Need this done cleanly - the check applies to mounting as a drive
            if (Path.GetDirectoryName(contentRoot) != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(contentRoot));
            }

            m_FsWrapper = new FileSystem(m_Volume, m_ObjectNameProvider);
            m_Host = new FileSystemHost(m_FsWrapper);
            m_FsWrapper.FileSystemFailure += OnFsFailure;

            int mountResult = m_Host.Mount(m_ContentRoot);

            if (mountResult != 0)
            {
                System.Diagnostics.Debug.Assert(false, $"Mount failure: {mountResult}");
            }
        }

        // TFS infrastructure

#warning TODO: Adapter should be disposable?
        private FileSystem m_FsWrapper;

        public bool VV_UseCache => (m_Volume.Cache != null);
        public uint VV_MaximumCacheSize => m_Volume.Cache.MaximumCacheSize;
        public string VV_StorePath => (m_Volume.BlockStore as WW.VV.Core.Stores.OnDemandStore).RootPath;

        public ILogger? Logger => this.m_Volume.Logger;

        public void Dispose()
        {
            if (true)
            {
                m_Host?.Dispose();
                m_Host = null;

                m_FsWrapper.FileSystemFailure -= OnFsFailure;

                m_Volume.VolumeFailure -= OnVolumeFailure;
                m_Volume?.Dispose();
                m_Volume = null;
            }

            //base.Dispose(disposing);
        }

        public WW.VV.Common.Configuration.Volume GetVolumeConfiguration()
        {
            return m_Volume.GetVolumeConfiguration();
        }

        public delegate void AdapterFailureDelegate(string message);
        public event AdapterFailureDelegate AdapterFailure;

        private void OnVolumeFailure(string message)
        {
            AdapterFailure?.Invoke($"Inner volume failed: '{message}'");
        }

        private void OnFsFailure(string message)
        {
            AdapterFailure?.Invoke($"Inner file system failed: '{message}'");
        }

        public uint VolumeHandle { get; private set; }
        public string MountPath => m_MountConfiguration.MountPath;

        public DateTime CreationTime { get; private set; } = DateTime.UtcNow;

        public Volume Volume { get; private set; }

        private DriverWrapperInteropProxy m_InteropProxy;

        /// <summary>
        /// Member since we need them (callback addresses passed to Native) to remain valid for the duration of the session.
        /// </summary>
        private NativeMethods.VolumeSettings m_Settings;
        private Common.Configuration.Volume m_MountConfiguration;

        public Session(Common.Configuration.Volume configuration)
        {
            m_MountConfiguration = configuration;
        }

        public uint Initialize(TargetFileSystem targetFileSystem = TargetFileSystem.TFS)
        {
            Volume = new Volume(this);
            m_InteropProxy = new DriverWrapperInteropProxy(this);

            m_Settings = new NativeMethods.VolumeSettings()
            {
                Callbacks = new NativeMethods.VolumeCallbacks()
                {
                    Create = m_InteropProxy.HandleIrpMjCreate,
                    Cleanup = m_InteropProxy.HandleIrpMjCleanup,
                    Close = m_InteropProxy.HandleIrpMjClose,
                    QueryInformation = m_InteropProxy.HandleIrpMjQueryInformation,
                    DirectoryControl = m_InteropProxy.HandleIrpMjDirectoryControl,
                    Read = m_InteropProxy.HandleIrpMjRead,
                },
                Parameters = new NativeMethods.VolumeParameters()
                {
                    MaxConcurrentRequests = 4,
                    IrpTimeoutInMs = 1000 * 1200,
                    IoBufferSizeInBytes = 128 * 1024,
                    TargetFS = targetFileSystem
                },
                MountPath = this.MountPath,
                VolumeStableGUID = Guid.NewGuid()
            };

            Volume.UpdateLayout(m_MountConfiguration.Layers);

            uint result = NativeMethods.CreateVolume(m_Settings, out uint volumeHandle);

            VolumeHandle = volumeHandle;

            return result;
        }

        protected override void Dispose(bool disposing)
        {
            uint result = NativeMethods.DestroyVolume(VolumeHandle);

            base.Dispose(disposing);
        }

    }
}