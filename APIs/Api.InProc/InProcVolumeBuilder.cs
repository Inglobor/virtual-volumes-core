using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using WW.VV.Adapters.Common;
using WW.VV.Api.Configuration;
using WW.VV.Api.Factories;
using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.Common.Configuration;
using WW.VV.Core.Stores;

namespace WW.VV.Api.InProc
{
    /// <summary>
    /// Configurables pertaining to volume executing in current process.
    /// </summary>
    public interface IInProcVolumeBuilder: IVolumeBuilder
    {
        IInProcVolumeBuilder WithExternalCache(Core.Cache cacheInstance);
        IInProcVolumeBuilder WithCache(Core.Cache? cacheInstance, bool passOwnership = false);
        IObjectNameProvider? ObjectNameProvider { get; }

        IInProcVolumeBuilder WithObjectNameProvider(IObjectNameProvider instance);
        WW.VV.Content.Perforce.ContentServer.Core? P4ContentServerCore { get; }
        bool PassP4ContentServerCoreOwnership { get; }
        IInProcVolumeBuilder UseContentServer(ILowLevelContentServer contentServer, bool passOwnership = false);
        IInProcVolumeBuilder UseDirectoryCache(IDirectoryCache directory);
        uint CacheBlockCount { get; }
        WW.VV.Common.Configuration.Cache CacheConfiguration { get; }
        IInProcVolumeBuilder WithCacheBlockCount(uint count);
        // IInProcVolumeBuilder WithLogger(ILogger logger);

        IInProcVolumeBuilder UseP4ImageCache(IUnbufferedDiskContentCache2? instance);
        IInProcVolumeBuilder UseP4ImageCachePath(string path);

        IInProcVolumeBuilder UseP4ContentApiService(ServerApi contentApiService);

        ILocalStore? Store { get; }

        IInProcVolumeBuilder WithLocalStore(ILocalStore instance);
        IInProcVolumeBuilder UseAdapterManager(IAdapterManager adapterManager);

        Adapters.Common.IVirtualVolume BuildVolume();
    }

    public class InProcVolumeBuilder: SingularVolumeBuilder, IInProcVolumeBuilder
    {
        protected IUnbufferedDiskContentCache2? p4ImageCache;
        protected string? P4ImageCacheRoot;
        
        public static IInProcVolumeBuilder CreateBuilder()
        {
            return new InProcVolumeBuilder();
        }

        public static IInProcVolumeBuilder FromConfiguration(MountConfiguration configuration)
        {
            InProcVolumeBuilder builder = new()
            {
                m_VolumeConfiguration = configuration.Volume,
                m_HostConfiguration = configuration.Host,
                m_RuntimeConfiguration = configuration.Runtime,
                m_ContentSourceBuilder = new(configuration.ContentServer),
                // m_LifetimeConfiguration = configuration.Lifetime,
                AdapterConfiguration = configuration.Adapter,
            };

            return builder;
        }

        // TODO...
        public Core.Cache? CacheInstance { get; private set; }
        public bool PassCacheOwnership { get; private set; } = true;

        public IInProcVolumeBuilder WithExternalCache(Core.Cache cacheInstance)
        {
            CacheInstance = cacheInstance;
            PassCacheOwnership = false;

            return this;
        }

        public IInProcVolumeBuilder WithCache(Core.Cache? cacheInstance, bool passOwnership = false)
        {
            CacheInstance = cacheInstance;
            PassCacheOwnership = passOwnership;

            return this;
        }
        public IInProcVolumeBuilder UseP4ImageCache(IUnbufferedDiskContentCache2? instance)
        {
            p4ImageCache = instance;

            return this;
        }
        public IInProcVolumeBuilder UseP4ImageCachePath(string path)
        {
            P4ImageCacheRoot = path;

            return this;
        }

        public IObjectNameProvider? ObjectNameProvider { get; private set; }

        public IInProcVolumeBuilder WithObjectNameProvider(IObjectNameProvider instance)
        {
            ObjectNameProvider = instance;

            return this;
        }

        public WW.VV.Content.Perforce.ContentServer.Core? P4ContentServerCore { get; private set; }
        public bool PassP4ContentServerCoreOwnership { get; private set; }
        private IDirectoryCache? m_TmpP4CsDirectoryCache;
        private ServerApi? m_P4ContentApiService;

        public IInProcVolumeBuilder UseContentServer(ILowLevelContentServer contentServer, bool passOwnership = false)
        {
            P4ContentServerCore = new(contentServer);
            PassP4ContentServerCoreOwnership = passOwnership;

            return this;
        }

        public IInProcVolumeBuilder UseDirectoryCache(IDirectoryCache directory)
        {
            m_TmpP4CsDirectoryCache = directory;

            return this;
        }

        public IInProcVolumeBuilder UseP4ContentApiService(ServerApi contentApiService)
        {
            m_P4ContentApiService = contentApiService;

            return this;
        }

        public uint CacheBlockCount { get; private set; } = 16 * 1024;
        public WW.VV.Common.Configuration.Cache CacheConfiguration => new()
        {
            BlockCount = CacheBlockCount
        };

        public IInProcVolumeBuilder WithCacheBlockCount(uint count)
        {
            CacheBlockCount = count;

            return this;
        }

        public ILocalStore? Store { get; private set; }

        public IInProcVolumeBuilder WithLocalStore(ILocalStore instance)
        {
            Store = instance;

            return this;
        }

        private void Tmp_BuildCss(Common.Configuration.CsVolumeContextConfiguration contentSources, IVolumeContext context, IUnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent, ILogger? logger)
        {
            foreach (var contentSource in contentSources.ContentSources)
            {
                context.RegisterSource(contentSource, p4ImageCache, RequireCachedContent);
            }

            foreach (var remoteSource in contentSources.RemoteSources)
            {
                context.RegisterSource(remoteSource);
            }

            // TODO: Legacy?
            foreach (var contentSource in m_ContentSources)
            {
                context.RegisterSource(contentSource);
            }

            foreach (var remoteSource in m_RemoteContentSources)
            {
                context.RegisterSource(remoteSource);
            }
        }

        private IAdapterManager? m_AdapterManager;

        public IInProcVolumeBuilder UseAdapterManager(IAdapterManager adapterManager)
        {
            m_AdapterManager = adapterManager;
            
            return this;
        }

        public Adapters.Common.IVirtualVolume BuildVolume()
        {
            IAdapterVolume volume = BuildVolumeStub(out IContentServer _);

            List<IDisposable> hackOwned = new List<IDisposable>();

            if (PassP4ContentServerCoreOwnership && (P4ContentServerCore?.GetContentServer() != null))
            {
                hackOwned.Add(P4ContentServerCore.GetContentServer());
            }

            if (PassCacheOwnership)
            {
                hackOwned.Add(CacheInstance);
            }

            try
            {
                return ConstructVirtualVolume(volume, hackOwned);
            }
            catch
            {
                (volume as IDisposable)?.Dispose();

                throw;
            }
        }

        internal IAdapterVolume BuildVolumeStub(out IContentServer contentServer)
        {
            if (CacheInstance == null)
            {
                CacheInstance = new(CacheConfiguration, m_Logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
            }

            if ((Store == null) && (m_HostConfiguration.StorageRoot == null))
            {
                throw new InvalidOperationException("Either explicit store or root location needs to be set.");
            }

            Store ??= WW.VV.Core.Stores.Factory.GetOnDemandStore(m_HostConfiguration.StorageRoot!, logger: EffectiveLogger, createAlways: m_HostConfiguration.CreateAlways ?? true, volumeFreeSpaceThreshold: m_HostConfiguration.VolumeFreeSpaceThreshold);
            ObjectNameProvider ??= ObjectNameProviderFactory.GetObjectNameProvider();

            IUnbufferedDiskContentCache2? effectiveP4ImageCache = null;

            if (P4ImageCacheRoot != null)
            {
                effectiveP4ImageCache = UnbufferedDiskContentCache2.Deserialize(P4ImageCacheRoot) ?? UnbufferedDiskContentCache2.CreateNew(P4ImageCacheRoot);
            }

            effectiveP4ImageCache ??= p4ImageCache;

            P4ServerApiComponent p4ApiComponent = new(m_P4ContentApiService, EffectiveLogger);

            var contentSourceFactory = new Content.Perforce.ContentServer.Sources.ContentSourceFactory(EffectiveLogger, null, p4ApiComponent.Api, ObjectNameProvider, effectiveP4ImageCache);

            contentSourceFactory.RegisterFactory(new WW.VV.Layers.Perforce.Workspace.ContentSources.Static.Factory());
            // For compatibility
            contentSourceFactory.RegisterFactory(new WW.VV.Layers.Perforce.Workspace.ContentSources.Static.ObsoleteFactory());

            VolumeContext context = new(EffectiveLogger, ObjectNameProvider, contentSourceFactory: contentSourceFactory, server: P4ContentServerCore?.GetContentServer(), settings: new Settings(), directoryCache: m_TmpP4CsDirectoryCache, p4Api: p4ApiComponent.Api);

            contentServer = context;
            context.DbgSetPurpose("Global VC");

            Tmp_BuildCss(m_ContentSourceBuilder.Configuration, context, effectiveP4ImageCache, m_ContentSourceBuilder.Configuration.RequireCachedContent, EffectiveLogger);

            Layers.Factory.LayerFactory factory = new Layers.Factory.LayerFactory(context, contentSourceBuilder: contentSourceFactory);

            factory.RegisterFactory(new WW.VV.Layers.Perforce.Workspace.Factory());
            factory.RegisterFactory(new WW.VV.Layers.Filter.Factory());

            Core.Volume volume = new(Configuration, ObjectNameProvider, CacheInstance, Store, EffectiveLogger);

            // TODO: Use this once I only create stuff dependent on P4 content API on demand/...
            // volume.RegisterComponentType<P4ServerApiComponent>((owner) => new P4ServerApiComponent(owner.Logger));
            volume.RegisterComponent(p4ApiComponent);
            volume.RegisterComponent(new VolumeContextComponent(context, "Global VC"));

            try
            {
                volume.Initialize(Configuration, factory);

                return volume;
            }
            catch (Exception error)
            {
                EffectiveLogger.LogError("Failed to initialize volume: {Error}", error);

                volume.Dispose();

                throw;
            }
        }

        protected IVirtualVolume ConstructVirtualVolume(WW.VV.Adapters.Common.IAdapterVolume volume, List<IDisposable> hackOwnedDisposables)
        {
            switch (AdapterConfiguration)
            {
                case RawAdapterConfiguration raw:
                    return new WW.VV.Adapters.Raw.VirtualVolume(volume, hackOwnedDisposables);

                default:
                    {
                        if (m_AdapterManager == null)
                        {
                            throw new InvalidOperationException($"AdapterManager is not set. Use {nameof(UseAdapterManager)} to define it.");
                        }

                        IVirtualVolume? finalVolume = m_AdapterManager.TryGetVolume(AdapterConfiguration, volume, m_HostConfiguration.MountPath, ObjectNameProvider, hackOwnedDisposables, m_LoggerFactory ?? NullLoggerFactory.Instance);

                        if (finalVolume != null)
                        {
                            return finalVolume;
                        }

                        throw new InvalidOperationException($"No compatible adapter found");
                    }
            }
        }
        public override IVirtualVolume Build()
        {
            return BuildVolume();
        }
    }
}
