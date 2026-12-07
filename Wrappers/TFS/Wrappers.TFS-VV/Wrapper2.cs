using WW.VV.Wrappers.Common;
using WW.VV.Core;

using System.Security.AccessControl;
using Wrappers.VV;
using Wrappers.NTFS;
using System.Collections;
using WW.VV.Adapters.TFS;
using WW.VV.Layers.Factory;
using Microsoft.Extensions.Logging;
using System.Runtime.CompilerServices;
using WW.VV.Common.Paths;

namespace WW.VV.Wrappers.TFS_VV
{
    // Note: This is Windows-only, obviously!
    // TODO: Add some sort of "this really is for Windows, this file is Windows-only etc."
    public class TFS_VVFileSystemWrapper2 : Tmp_ContentLayer, IDisposable
    {
        private Adapter m_Adapter;

        // public override string ID => "TFS";
        protected readonly string m_TestSpaceRoot;

        public string Root => m_TestSpaceRoot;

        public virtual string ID => "NTFS-base";

        public object? Tag { get; private set; }

        public ILogger Logger { get; init; }

        /// <summary>
        /// Creates a TFS wrapper on top of VV one.
        /// </summary>
        public static TFS_VVFileSystemWrapper2 Create(VvFileSystemWrapper baseWrapper, string suffix, object? tag = null, ILogger? logger = null)
        {
            var contents = baseWrapper.Decompose();
            var wrapper = new TFS_VVFileSystemWrapper2(suffix, contents.Volume, contents.ObjectNameProvider, logger, tag ?? baseWrapper.Tag);

            //wrapper.WaitForInit();

            return wrapper;
        }
        public static TFS_VVFileSystemWrapper2 Create(VvApiContentAdapter baseWrapper, string suffix, object? tag = null, ILogger? logger = null)
        {
            var contents = baseWrapper.Decompose();
            var wrapper = new TFS_VVFileSystemWrapper2(suffix, contents.Volume, contents.ObjectNameProvider, logger, tag ?? baseWrapper.Tag);

            //wrapper.WaitForInit();

            return wrapper;
        }


        public static string TempPathRoot = Path.GetTempPath();

        public TFS_VVFileSystemWrapper2(string testSpaceRootSuffix, Volume volume, IObjectNameProvider objectNameProvider, ILogger? logger, object? tag = null)
        {
            Logger = logger ?? NullLogger.Instance;
            m_TestSpaceRoot = $"{TempPathRoot}VV_Debug\\TFS{testSpaceRootSuffix}";

            if (true)
            {
                DeleteTestRoot();
            }

            Tag = tag;


            Logger.LogInformation("TFS volume: initializing...");

            System.Diagnostics.Debug.Assert(testSpaceRootSuffix != null);

            m_Adapter = new Adapter(m_TestSpaceRoot, volume, objectNameProvider);
            m_Adapter.AdapterFailure += OnAdapterFailure;

            Logger.LogInformation("TFS volume: adapter initializing...");

            m_Adapter.WaitForInit();

            Logger.LogInformation("TFS volume: initialized.");
        }


        public event IFileSystemWrapper.WrapperFailureDelegate WrapperFailure;

        protected void OnAdapterFailure(string message)
        {
            WrapperFailure?.Invoke($"Inner component failed: '{message}'");
        }


        protected void DeleteTestRoot()
        {
            if (Directory.Exists(m_TestSpaceRoot))
            {
                DirectoryInfo info = new(m_TestSpaceRoot);

                if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    info.Delete();
                }
                else
                {
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(m_TestSpaceRoot, String.Empty, SearchOption.AllDirectories))
                        {
                            File.SetAttributes(file, FileAttributes.Normal);
                        }
                    }
                    catch (DirectoryNotFoundException)
                    {
                    }

                    Directory.Delete(m_TestSpaceRoot, true);
                }
            }
        }


        protected bool m_DisposedValue;

        ~TFS_VVFileSystemWrapper2()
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


        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                Logger.LogInformation("TFS volume: disposing...");

                m_Adapter.AdapterFailure -= OnAdapterFailure;
                m_Adapter?.Dispose();
                m_Adapter = null;

                Logger.LogInformation("TFS volume: adapter disposed.");
            }

            // base.Dispose(disposing);
        }

        /// <summary>
        /// <see cref="WindowsFileSystemWrapperBase.Restart"/>
        /// </summary>
        /// <remarks>
        /// Implemented by shutting down the TFS volume completely, serializing internal VV volume, deserializing it again, and creating new TFS volume around it.
        /// </remarks>
        public void Restart()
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
}