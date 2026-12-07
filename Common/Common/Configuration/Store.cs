namespace WW.VV.Common.Configuration
{
    /// <summary>
    /// Defines store-related configurables.
    /// </summary>
    public class Store
    {
        public static readonly TimeSpan DefaultFrameSpan = TimeSpan.FromSeconds(60);

        /// <summary>
        /// Store frame duration - how long does it take before modified frame is closed.
        /// </summary>
        public TimeSpan FrameSpan { get; set; } = DefaultFrameSpan;

        public const bool DefaultForceApplyOnTermination = false;

        /// <summary>
        /// Determines whether store forces frame application when terminating (disposal-time).
        /// </summary>
        public bool ForceApplyOnTermination { get; set; } = DefaultForceApplyOnTermination;
    }
}