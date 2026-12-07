using WW.VV.Wrappers.Common;
using WW.VV.Core;

using System.Security.AccessControl;
using Wrappers.VV;
using Wrappers.NTFS;
using System.Collections;
using WW.VV.Layers.Factory;
using Microsoft.Extensions.Logging;
using System.Runtime.CompilerServices;
using WW.VV.Common.Paths;

namespace WW.VV.Wrappers.TFS
{
    // Note: This is Windows-only, obviously!
    // TODO: Add some sort of "this really is for Windows, this file is Windows-only etc."
    public class TFS_VVFileSystemWrapper : WindowsFileSystemWrapperBase
    {
        private Adapter m_Adapter;

        public override string ID => "TFS";

        /// <summary>
        /// Creates a TFS wrapper on top of VV one.
        /// </summary>
        public static TFS_VVFileSystemWrapper Create(VvApiContentAdapter baseWrapper, string suffix, object? tag = null, ILogger? logger = null)
        {
            var contents = baseWrapper.Decompose();
            var wrapper = new TFS_VVFileSystemWrapper(suffix, contents.Volume, contents.ObjectNameProvider, logger, tag ?? baseWrapper.Tag);

            //wrapper.WaitForInit();

            return wrapper;
        }

        //private void WaitForInit()
        //{
        //    while (true)
        //    {
        //        int res = GetVolumeInformation(out string _);

        //        if (res == 0)
        //        {
        //            return;
        //        }

        //        if (res == 995)
        //        {
        //            Thread.Yield();
        //        }
        //        else
        //        {
        //            System.Diagnostics.Debugger.Break();
        //        }
        //    }
        //}

        public static string TempPathRoot = Path.GetTempPath();

        public TFS_VVFileSystemWrapper(string testSpaceRootSuffix, Volume volume, IObjectNameProvider objectNameProvider, ILogger? logger, object? tag = null) :
            base($"{TempPathRoot}VV_Debug\\TFS{testSpaceRootSuffix}", tag, logger: logger)
        {
            Logger.LogInformation("TFS volume: initializing...");

            System.Diagnostics.Debug.Assert(testSpaceRootSuffix != null);

            m_Adapter = new Adapter(m_TestSpaceRoot, volume, objectNameProvider);
            m_Adapter.AdapterFailure += OnAdapterFailure;

            Logger.LogInformation("TFS volume: adapter initializing...");

            m_Adapter.WaitForInit();

            Logger.LogInformation("TFS volume: initialized.");
        }


        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Logger.LogInformation("TFS volume: disposing...");

                m_Adapter.AdapterFailure -= OnAdapterFailure;
                m_Adapter?.Dispose();
                m_Adapter = null;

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
            //Thread.Sleep(10000);

            var settings = GetRestartSettings();

            ILogger? logger = m_Adapter.Logger;

            Stop();
            StartFromSettings(settings, logger);
        }

        public void Stop()
        {
            m_Adapter.AdapterFailure -= OnAdapterFailure;
            m_Adapter.Dispose();
            m_Adapter = null;
        }

        public void StartFromSettings(RestartSettings settings, ILogger logger)
        {
            Cache? newCache = (settings.useCache ? new(new WW.VV.Common.Configuration.Cache() { BlockCount = settings.cacheSize }) : null);
            var objectNameProvider = new DefaultObjectNameProvider();

            WW.VV.Core.Stores.OnDemandStore newStore = new(settings.storePath, fromScratch: false);
            
            var volume = new Volume(settings.volumeConfig, objectNameProvider, newCache, newStore, new ContentSourceFactory(), logger);
            
            volume.Initialize(settings.volumeConfig);

            m_Adapter = new(m_TestSpaceRoot, volume, objectNameProvider);
            m_Adapter.AdapterFailure += OnAdapterFailure;
            m_Adapter.WaitForInit();
        }

        public RestartSettings GetRestartSettings()
        {
            return new RestartSettings()
            {
                useCache = this.m_Adapter.VV_UseCache,
                cacheSize = m_Adapter.VV_MaximumCacheSize,
                storePath = m_Adapter.VV_StorePath,
                volumeConfig = m_Adapter.GetVolumeConfiguration()
            };
        }
    }

    // TODO: Just a hack
    public class RestartSettings
    {
        public bool useCache { get; set; }
        public uint cacheSize { get; set; }
        public string storePath { get; set; }
        public WW.VV.Common.Configuration.Volume volumeConfig { get; set; }
    }
}