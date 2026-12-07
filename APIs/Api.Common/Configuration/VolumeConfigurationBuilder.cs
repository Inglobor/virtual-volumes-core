using WW.VV.Common.Configuration;

namespace WW.VV.Api.Configuration
{
    public struct VolumeConfigurationBuilder
    {
        private readonly List<LayerBase> m_Layers = new();

        public VolumeConfigurationBuilder()
        {
        }

        public void AddEmptyLocalLayer(string name = "local", string path = "")
        {
            m_Layers.Add(new WW.VV.Layers.Local.Configuration(name, path));
        }
        public void AddLayer(LayerBase layer)
        {
            m_Layers.Add(layer);
        }
        public WW.VV.Common.Configuration.Volume GetConfiguration()
        {
            return new WW.VV.Common.Configuration.Volume(m_Layers) { Store = new() { ForceApplyOnTermination = ForceApplyOnTermination.GetValueOrDefault(Common.Configuration.Store.DefaultForceApplyOnTermination), FrameSpan = FrameSpan.GetValueOrDefault(Common.Configuration.Store.DefaultFrameSpan) } };
        }

        public TimeSpan? FrameSpan { get; private set; } = null;
        public bool? ForceApplyOnTermination { get; private set; } = null;

        public void AddStoreConfiguration(bool forceFrameApplicationOnExit, TimeSpan? frameSpan = null)
        {
            ForceApplyOnTermination = forceFrameApplicationOnExit;
            FrameSpan = frameSpan;
        }

        public void AddStoreConfiguration(TimeSpan? frameSpan = null)
        {
            FrameSpan = frameSpan;
        }
    }
}