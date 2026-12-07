using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using WW.VV.Api.Factories;
using WW.VV.Common.Serialization.Json;
using WW.VV.Content.Perforce.Common;
using WW.VV.Core.APIs;
using WW.VV.Hosting.Server.Services;

namespace WW.VV.Hosting.Server.Support
{
    static class JsonDeserializationHelpers
    {
        public static DynamicTypeRegistry GetTypeRegistry()
        {
            // TODO: This pretty much duplicates the setup in Api, maybe I could reuse at least something, or have those types auto-register?
            DynamicTypeRegistry typeRegistry = new();

            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.Local.Configuration));
            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.Static.Configuration));
            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.PerforceMirror.Configuration));
            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(WW.VV.Layers.PerforceShelve.Configuration));

            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(KeysAtChangelistCsDescriptor));
            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(StreamAtChangeListCsDescriptor));
            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(StreamSizesAtChangeListCsDescriptor));
            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(SubTreeAtChangeListCsDescriptor));

            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.RemoteContentSourceDescriptorBase), typeof(ServerInformationSourceDescriptor));
            typeRegistry.AddType(typeof(WW.VV.Common.Configuration.RemoteContentSourceDescriptorBase), typeof(MetaDataProxyInformationSourceDescriptor));

            WW.VV.Layers.Perforce.Workspace.Configuration.LocalRegistrar.RegisterTypes(typeRegistry);
            WW.VV.Layers.Filter.LocalRegistrar.RegisterTypes(typeRegistry);

            return typeRegistry;
        }

        public static DefaultJsonTypeInfoResolver GetJsonTypeResolver()
        {
            return GetJsonTypeResolver(GetTypeRegistry());
        }

        public static DefaultJsonTypeInfoResolver GetJsonTypeResolver(DynamicTypeRegistry registry)
        {
            List<DerivedTypeSet> derivedTypes = registry.GetTypes();

            return new PolymorphicTypeResolver(derivedTypes);
        }

        public static DefaultJsonTypeInfoResolver GetTypeResolver(IServiceProvider serviceProvider)
        {
            DynamicTypeRegistry registry = GetTypeRegistry();
            PluginService pluginService = serviceProvider.GetRequiredService<PluginService>();

            pluginService.RegisterDynamicTypes(registry);

            return GetJsonTypeResolver(registry);
        }
    }
}
