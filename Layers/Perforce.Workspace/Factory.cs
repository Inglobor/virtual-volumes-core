using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Api;
using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources;
using WW.VV.Core;
using WW.VV.Layers.Perforce.Workspace.Components;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Remote;

namespace WW.VV.Layers.Perforce.Workspace
{
    public class Factory : ILayerTypeFactory
    {
        public Type RegistrationType => typeof(Configuration.Configuration);

        public LayerBase CreateLayer(ILayerBuilder builder, Volume owner, Common.Configuration.LayerBase layerConfiguration)
        {
            Configuration.Configuration? specificConfiguration = layerConfiguration as Configuration.Configuration;

            if (specificConfiguration == null)
            {
                throw new NotSupportedException("Configuration type not supported by the factory.");
            }

            if (specificConfiguration.Server == null)
            {
#warning TODO: pass in logger and log the issue
                throw new ArgumentException("`Server` not set");
            }

            VolumeContext volumeSourceContext = ConstructVolumeContentServer(builder.P4ContentServer.LocalServer, builder.ContentSourceBuilder.P4ImageCache, owner, specificConfiguration, false);

            owner.RegisterComponent(new VolumeContextComponent(volumeSourceContext, "Workspace VC"));

            return WW.VV.Layers.Perforce.Workspace.Layer.CreateLayer(owner, specificConfiguration, volumeSourceContext, true, hackFixedContent: true);
        }

        internal static VolumeContext ConstructVolumeContentServer(ILowLevelContentServer? localServer, IUnbufferedDiskContentCache2? imageCache, Volume owner, Configuration.Configuration specificConfiguration, bool requireQueriedContent)
        {
            P4ServerApiComponent? p4ApiComponent = owner.GetComponentByType<P4ServerApiComponent>(createIfNeeded: true);

            VolumeContext volumeSourceContext = new WW.VV.Content.Perforce.ContentServer.VolumeContext(owner.Logger, owner.ObjectNameProvider, server: localServer, contentSourceFactory: new ContentSourceFactory(owner.Logger, p4ImageCache: imageCache), settings: null, directoryCache: specificConfiguration.StoreRoot == null ? null : new DirectoryCache(specificConfiguration.StoreRoot, owner.Logger, deserialize: true), p4Api: p4ApiComponent.Api);

            volumeSourceContext.DbgSetPurpose("Workspace VC");

            // Register static source
            ContentSources.Static.Builder.FromDescriptor(volumeSourceContext, new Configuration.LayoutContentSourceDescriptor() { WorkspaceName = specificConfiguration.WorkspaceName, Serializable = true, Server = specificConfiguration.Server.ServerAddress, User = specificConfiguration.Server.User, Tickets = specificConfiguration.Server.Tickets, TrustFile = specificConfiguration.Server.TrustFile, ProxyUrl = specificConfiguration.ProxyUrl, ProxyInteropTimeoutInMs = (long) specificConfiguration.PerforceRequestTimeout.GetValueOrDefault().TotalMilliseconds }, imageCache, false, requireQueriedContent, owner.Logger);

            // Register "sizes" source
            ContentSources.Sizes.Builder.FromDescriptor(volumeSourceContext, new Configuration.SizesContentSourceDescriptor() { WorkspaceName = specificConfiguration.WorkspaceName, Serializable = true, Server = specificConfiguration.Server.ServerAddress, User = specificConfiguration.Server.User, Tickets = specificConfiguration.Server.Tickets, TrustFile = specificConfiguration.Server.TrustFile, ProxyUrl = specificConfiguration.ProxyUrl, ProxyInteropTimeoutInMs = (long) specificConfiguration.PerforceRequestTimeout.GetValueOrDefault().TotalMilliseconds }, imageCache, false, requireQueriedContent, owner.Logger);

            // Register remote "get node" source
            volumeSourceContext.RegisterSource(new WorkspaceInformationSource(specificConfiguration.Server.ServerAddress, specificConfiguration.WorkspaceName, p4ApiComponent.Api, owner.Logger));

            if (specificConfiguration.ProxyUrl != null)
            {
                // Register "keys" source
                KeysAtChangelistCsDescriptor desc = new KeysAtChangelistCsDescriptor()
                {
                    Name = "Workspace content keys",
                    Serializable = true,
                    Server = specificConfiguration.Server.ServerAddress,
                    User = specificConfiguration.Server.User,
                    Path = specificConfiguration.WorkspaceName,
                    // WorkspaceName = ,
                    ProxyUrl = specificConfiguration.ProxyUrl,
                    Mode = KeyQueryMode.Workspace,
                    RequestTimeout = specificConfiguration.PerforceRequestTimeout
                };

                ContentSourceFactory.CreateSourceUsingFactory(volumeSourceContext,
                    desc,
                    imageCache, false, requireQueriedContent, owner.Logger, new WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Factory(desc, owner.Logger ?? NullLogger.Instance));

                // Register proxy source itself
                volumeSourceContext.RegisterSource(new MetaDataProxyInformationSourceDescriptor() { Server = specificConfiguration.Server.ServerAddress, ProxyUri = new Uri(specificConfiguration.ProxyUrl) });
            }

            return volumeSourceContext;
        }
    }
}
