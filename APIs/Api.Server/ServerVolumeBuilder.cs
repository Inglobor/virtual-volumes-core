using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32;

using System.Text.Json.Serialization.Metadata;

using WW.VV.Adapters.Common;
using WW.VV.Api.Configuration;
using WW.VV.Api.Factories;
using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Common.Serialization.Json;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core.APIs;

namespace WW.VV.Api.Server
{
    public class ServerVolumeBuilder : SingularVolumeBuilder, IServerVolumeBuilder
    {
        private ServerVolumeBuilder()
        {
            RegisterDerivedTypes();
        }

        public static IServerVolumeBuilder CreateBuilder()
        {
            return new ServerVolumeBuilder();
        }

        // TODO: Nuke me
        public IObjectNameProvider? ObjectNameProvider { get; private set; }

        // TODO Nuke me
        public uint CacheBlockCount { get; private set; } = 16 * 1024;
        public WW.VV.Common.Configuration.Cache CacheConfiguration => new()
        {
            BlockCount = CacheBlockCount
        };

        public Adapters.Common.IVirtualVolume BuildVolume()
        {
            return ConstructRemoteVolume();
        }
        public override IVirtualVolume Build()
        {
            return BuildVolume();
        }

        private IVirtualVolume ConstructRemoteVolume()
        {
            if (m_HostServerUri == null)
            {
                // TODO: Error/fail/...
                throw new NotSupportedException();
            }

            return new WW.VV.Adapters.Remote.VirtualVolume(m_Logger ?? NullLogger.Instance, m_HostServerUri, ToMountConfiguration(), transient: (m_LifetimeConfiguration.Mode == VolumeLifetimeMode.Transient), derivedTypes: m_TypeRegistry.GetTypes(), clientTag: m_ClientTag);
        }

        public IVirtualVolume? TryGetVolumeForTag(string clientTag, TimeSpan? httpTimeout)
        {
            if (m_HostServerUri == null)
            {
                throw new InvalidOperationException($"Host service Uri not defined");
            }

            return WW.VV.Adapters.Remote.ServerHttpInteropAdapter.GetVolumeForTag(m_TypeRegistry.GetTypes(), m_HostServerUri, clientTag, httpTimeout, m_Logger ?? NullLogger.Instance);
        }

        private void RegisterDerivedTypes()
        {
            // TODO: This should be more dynamic?
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.Local.Configuration));
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.Static.Configuration));
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.PerforceMirror.Configuration));
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.PerforceShelve.Configuration));
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.Perforce.Workspace.Configuration.Configuration));
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.Filter.Configuration));

            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(KeysAtChangelistCsDescriptor));
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(StreamAtChangeListCsDescriptor));
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(StreamSizesAtChangeListCsDescriptor));
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(SubTreeAtChangeListCsDescriptor));

            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.RemoteContentSourceDescriptorBase), typeof(ServerInformationSourceDescriptor));
            m_TypeRegistry.AddType(typeof(WW.VV.Common.Configuration.RemoteContentSourceDescriptorBase), typeof(MetaDataProxyInformationSourceDescriptor));

            m_TypeRegistry.AddType(typeof(WW.VV.Adapters.Common.AdapterConfiguration), typeof(RawAdapterConfiguration));
        }

        private string? m_ClientTag;

        public IVolumeBuilder WithClientTag(string clientTag)
        {
            m_ClientTag = clientTag;

            return this;
        }

        private Uri? m_HostServerUri;

        public IVolumeBuilder WithHost(Uri hostAddress)
        {
            m_HostServerUri = hostAddress;

            return this;
        }

        public IVolumeBuilder WithP4ImageCache(bool enable)
        {
            m_ContentSourceBuilder.Configuration.EnableP4ImageCache = enable;

            return this;
        }

        private Core.Common.Configuration.MountConfiguration ToMountConfiguration()
        {
            Core.Common.Configuration.MountConfiguration configuration = new()
            {
                Volume = m_VolumeConfiguration,
                Host = m_HostConfiguration,
                Runtime = m_RuntimeConfiguration,
                ContentServer = m_ContentSourceBuilder.Configuration,
                Lifetime = m_LifetimeConfiguration,
                Adapter = AdapterConfiguration
            };

            return configuration;
        }

        protected WW.VV.Common.Configuration.Lifetime m_LifetimeConfiguration = new();

        /// <summary>
        /// Provides configuration endpoint for _Lifetime_.
        /// </summary>
        public IVolumeBuilder ConfigureLifetime(Action<Lifetime> action)
        {
            action(m_LifetimeConfiguration);

            return this;
        }

    }
}
