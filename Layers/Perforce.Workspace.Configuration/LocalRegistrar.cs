using WW.VV.Api.Factories;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.Perforce.Workspace.Configuration
{
    public static class LocalRegistrar
    {
        public static void RegisterTypes(DynamicTypeRegistry registry)
        {
            registry.AddType(typeof(WW.VV.Common.Configuration.LayerBase), typeof(Layers.Perforce.Workspace.Configuration.Configuration));
            registry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(Layers.Perforce.Workspace.Configuration.SizesContentSourceDescriptor));
            registry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(Layers.Perforce.Workspace.Configuration.StaticContentSourceDescriptor));
            registry.AddType(typeof(WW.VV.Common.Configuration.ContentSourceDescriptorBase), typeof(Layers.Perforce.Workspace.Configuration.LayoutContentSourceDescriptor));
        }
    }
}
