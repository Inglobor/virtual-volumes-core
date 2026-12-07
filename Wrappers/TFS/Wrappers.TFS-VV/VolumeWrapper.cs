using WW.VV.Wrappers.Common;
using WW.VV.Core;

using System.Security.AccessControl;
using System.Collections;
using Microsoft.Extensions.Logging;
using System.Runtime.CompilerServices;
using WW.VV.Wrappers.NTFS;

namespace WW.VV.Wrappers.TFS
{
    // Note: This is Windows-only, obviously!
    // TODO: Add some sort of "this really is for Windows, this file is Windows-only etc."
    public class WindowsVolumeFileSystemWrapper : WindowsFileSystemWrapperBase
    {
        private WW.VV.Adapters.Common.IVirtualVolume m_Volume;

        public override string ID => "WindowsVolume";

        /// <summary>
        /// Creates a TFS wrapper on top of VV one.
        /// </summary>
        public static WindowsVolumeFileSystemWrapper Create(WW.VV.Adapters.Common.IVirtualVolume volume, ILogger logger)
        {
            return new WindowsVolumeFileSystemWrapper(volume, logger);
        }

        public static string TempPathRoot = Path.GetTempPath();

        public WindowsVolumeFileSystemWrapper(WW.VV.Adapters.Common.IVirtualVolume volume, ILogger? logger, object? tag = null) :
            base(volume.MountPath, tag, logger: logger, deleteContents: false)
        {
            m_Volume = volume;
            m_Volume.Failure += OnVolumeFailure;

            Logger.LogInformation("TFS volume: initialized.");
        }

        private void OnVolumeFailure(string message)
        {
            Logger.LogWarning("Inner volume failed: {message}", message);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Logger.LogInformation("TFS volume: disposing...");

                m_Volume.Failure -= OnVolumeFailure;
                m_Volume?.Dispose();
                m_Volume = null;

                Logger.LogInformation("TFS volume: adapter disposed.");
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// <see cref="WindowsFileSystemWrapperBase.Restart"/>
        /// </summary>
        /// <remarks>
        /// Implemented by shutting down the TFS volume completely, serializing internal VV volume, deserializing it again, and creating new TFS volume around it.
        /// </remarks>
        public override void Restart()
        {
            throw new NotImplementedException();

            //var settings = GetRestartSettings();

            //Stop();
            //StartFromSettings(settings, Logger);
        }

        public void Stop()
        {
            m_Volume.Failure -= OnVolumeFailure;
            m_Volume.Dispose();
            m_Volume = null;
        }

        //public void StartFromSettings(RestartSettings settings, ILogger logger)
        //{
        //    Cache? newCache = (settings.useCache ? new(new WW.VV.Core.Configuration.Cache() { BlockCount = settings.cacheSize }) : null);
        //    var objectNameProvider = new DefaultObjectNameProvider();

        //    WW.VV.Core.Stores.OnDemandStore newStore = new(settings.storePath, fromScratch: false);
            
        //    var volume = new Volume(settings.volumeConfig, objectNameProvider, newCache, newStore, new LayerFactory(), logger);
            
        //    volume.Initialize(settings.volumeConfig);

        //    m_Volume = new(m_TestSpaceRoot, volume, objectNameProvider);
        //    m_Volume.AdapterFailure += OnAdapterFailure;
        //    m_Adapter.WaitForInit();
        //}

        //public RestartSettings GetRestartSettings()
        //{
        //    return new RestartSettings()
        //    {
        //        useCache = this.m_Volume.VV_UseCache,
        //        cacheSize = m_Volume.VV_MaximumCacheSize,
        //        storePath = m_Volume.VV_StorePath,
        //        volumeConfig = m_Volume.GetVolumeConfiguration()
        //    };
        //}
    }

    // TODO: Just a hack
    //public class RestartSettings
    //{
    //    public bool useCache { get; set; }
    //    public uint cacheSize { get; set; }
    //    public string storePath { get; set; }
    //    public VolumeConfiguration volumeConfig { get; set; }
    //}
}