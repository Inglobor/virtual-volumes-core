using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources;
using WW.VV.Core;

namespace WW.VV.Layers.Factory
{
    /// <summary>
    /// Constructs layer instances given the configuration.
    /// </summary>
    /// <remarks>
    /// Supports construction of well-known layer types as well as registered types.
    /// </remarks>
    public class LayerFactory: ILayerBuilder
    {
        public Content.Perforce.ContentServer.IContentServer? P4ContentServer { get; init; }

        public IContentSourceBuilder? ContentSourceBuilder { get; init; }

        public LayerFactory(Content.Perforce.ContentServer.IContentServer? p4ContentServer = null, IContentSourceBuilder? contentSourceBuilder = null)
        {
            P4ContentServer = p4ContentServer;
            ContentSourceBuilder = contentSourceBuilder;
        }

        public LayerBase CreateLayer(Volume owner, Common.Configuration.LayerBase layerConfiguration)
        {
            if (m_Factories.TryGetValue(layerConfiguration.GetType(), out ILayerTypeFactory? factory))
            {
                return factory.CreateLayer(this, owner, layerConfiguration);
            }

            if (layerConfiguration is WW.VV.Layers.Static.Configuration staticLayerCfg)
            {
                return CreateSpecificLayer(owner, staticLayerCfg);
            }
            else if (layerConfiguration is WW.VV.Layers.Local.Configuration localLayerCfg)
            {
                return CreateSpecificLayer(owner, localLayerCfg);
            }
            else if (layerConfiguration is WW.VV.Layers.LocalMirror.Configuration localMirrorLayerCfg)
            {
                return CreateSpecificLayer(owner, localMirrorLayerCfg);
            }
            // TODO: This should not be done like this, order dependent!!!
            else if (layerConfiguration is WW.VV.Layers.PerforceShelve.Configuration perforceShelveLayerCfg)
            {
                return CreateSpecificLayer(owner, perforceShelveLayerCfg);
            }
            else if (layerConfiguration is WW.VV.Layers.PerforceMirror.Configuration perforceMirrorLayerCfg)
            {
                return CreateSpecificLayer(owner, perforceMirrorLayerCfg, P4ContentServer);
            }

            throw new NotImplementedException($"Layer of type '{layerConfiguration}' not supported");
        }
        private LayerBase CreateSpecificLayer(Volume owner, WW.VV.Layers.PerforceShelve.Configuration layerConfiguration)
        {
            P4ServerApiComponent p4ApiComponent = owner.GetComponentByType<P4ServerApiComponent>(createIfNeeded: true);

            // Construct custom content server and stuff..
            // Input here should not be the CS but rather CAS backend...
            IContentSource? shelveContent = WW.VV.Content.Perforce.ContentServer.Sources.Shelve.Builder.ConstructSource(p4ApiComponent.Api, owner.ObjectNameProvider, layerConfiguration.Server.ServerAddress, layerConfiguration.Server.User, layerConfiguration.Server.Tickets, layerConfiguration.Server.TrustFile, layerConfiguration.DepotPath, layerConfiguration.ChangeListRevision);

            if (shelveContent == null)
            {
                throw new InvalidOperationException("Failed to initialize shelve layer!");
            }

            WW.VV.Content.Perforce.ContentServer.Settings settings = new();
            WW.VV.Content.Perforce.ContentServer.Shelve.Server server = new WW.VV.Content.Perforce.ContentServer.Shelve.Server(layerConfiguration.StoreRoot, owner.Logger, owner.ObjectNameProvider, p4ApiComponent.Api, settings);

            // TODO: Store root for cache is wrong?
            VolumeContext server2 = new WW.VV.Content.Perforce.ContentServer.VolumeContext(owner.Logger, owner.ObjectNameProvider, server: server, contentSourceFactory: ContentSourceBuilder, settings: settings, directoryCache: new DirectoryCache(layerConfiguration.StoreRoot, owner.Logger, deserialize: false), contentServerIsPrivate: true, p4Api: p4ApiComponent.Api);

            server2.DbgSetPurpose("Shelve VC");
            server2.RegisterSource(shelveContent);

            owner.RegisterComponent(new VolumeContextComponent(server2, "Shelve VC"));

            return WW.VV.Layers.PerforceMirror.Layer.CreateLayer(owner, layerConfiguration, server2, false);
        }

        private LayerBase CreateSpecificLayer(Volume owner, WW.VV.Layers.PerforceMirror.Configuration layerConfiguration, Content.Perforce.ContentServer.IContentServer? contentServer)
        {
            return WW.VV.Layers.PerforceMirror.Layer.CreateLayer(owner, layerConfiguration, contentServer);
        }

        private LayerBase CreateSpecificLayer(Volume owner, WW.VV.Layers.LocalMirror.Configuration layerConfiguration)
        {
            var layer = new WW.VV.Layers.LocalMirror.Layer(owner, 0);

            layer.Initialize(layerConfiguration);

            return layer;
        }

        private LayerBase CreateSpecificLayer(Volume owner, WW.VV.Layers.Local.Configuration layerConfiguration)
        {
            var layer = new WW.VV.Layers.Local.Layer(owner, 0);

            layer.Initialize(layerConfiguration);

            return layer;
        }

        private LayerBase CreateSpecificLayer(Volume owner, WW.VV.Layers.Static.Configuration staticLayerCfg)
        {
            var layer = new WW.VV.Layers.Static.Layer(owner, 0);

            layer.Initialize(staticLayerCfg);

            return layer;
        }

        public async Task<LayerBase> CreateLayerAsync(Volume owner, Common.Configuration.LayerBase layerConfiguration)
        {
            throw new NotImplementedException();
        }

        private readonly Dictionary<Type, ILayerTypeFactory> m_Factories = new();

        public void RegisterFactory(ILayerTypeFactory factory)
        {
            m_Factories.Add(factory.RegistrationType, factory);
        }

        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                }

                disposedValue = true;
            }
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}