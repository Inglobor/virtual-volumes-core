using WW.VV.Api.Factories;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.Filter
{
    public static class LocalRegistrar
    {
        public static void RegisterTypes(DynamicTypeRegistry registry)
        {
            registry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(Layers.Filter.Configuration));
            registry.AddType(typeof(WW.VV.Layers.Filter.ObjectConfigurationBase), typeof(Layers.Filter.DirectoryConfiguration));
        }
    }
}
