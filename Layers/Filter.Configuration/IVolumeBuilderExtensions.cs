using WW.VV.Api;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.Filter;

public static class IVolumeBuilderExtensions
{
    public static IVolumeBuilder WithFilterLayer(this IVolumeBuilder builder, string layerName, DirectoryConfiguration? content, string? layerLogicalPath = null)
    {
        builder.WithLayer(new Configuration(layerName, layerLogicalPath) { Content = content });
        builder.WithFilterLayerSupport();

        return builder;
    }

    public static IVolumeBuilder WithFilterLayerSupport(this IVolumeBuilder builder)
    {
        LocalRegistrar.RegisterTypes(builder.TypeRegistry);

        return builder;
    }
}
