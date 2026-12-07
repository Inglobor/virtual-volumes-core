namespace WW.VV.Core
{
    public interface ILayerTypeFactory
    {
        Type RegistrationType { get; }

        LayerBase CreateLayer(ILayerBuilder builder, Volume owner, WW.VV.Common.Configuration.LayerBase layerConfiguration);
    }
}