using WW.VV.Common.Configuration;

namespace WW.VV.Core.Common.Configuration
{
    /// <summary>
    /// Configuration of a mount request as a whole.
    /// </summary>
    public class MountConfiguration
    {
        public CsVolumeContextConfiguration ContentServer { get; set; } = new();

        public Volume Volume { get; set; } = new();
        public Host Host { get; set; } = new();
        public Runtime Runtime { get; set; } = new();

        public Lifetime Lifetime { get; set; } = new();

        public VV.Adapters.Common.AdapterConfiguration? Adapter { get; set; }
    }
}
