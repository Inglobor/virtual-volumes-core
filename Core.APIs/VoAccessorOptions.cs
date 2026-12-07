namespace WW.VV.Core.APIs
{
    /// <summary>
    /// Additional accessor options.
    /// </summary>
    [Flags]
    public enum VoAccessorOptions
    {
        Standard,
        OpenDirectory,
        /// <summary>
        /// If set, setter does not want an accessor returned (possibly just its presence flagged in returned information).
        /// </summary>
        NoAccessor,
        DeleteOnClose = 0x04000000,
    }
}