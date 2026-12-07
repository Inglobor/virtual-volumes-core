using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources;

namespace WW.VV.Core
{
    public interface ILayerBuilder: IDisposable
    {
        IContentServer? P4ContentServer { get; init; }
        IContentSourceBuilder? ContentSourceBuilder { get; init; }

        LayerBase CreateLayer(Volume owner, WW.VV.Common.Configuration.LayerBase layerConfiguration);
        Task<LayerBase> CreateLayerAsync(Volume owner, WW.VV.Common.Configuration.LayerBase layerConfiguration);

        void RegisterFactory(ILayerTypeFactory factory);
    }
}