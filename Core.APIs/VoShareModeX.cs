namespace WW.VV.Core.APIs
{
    /// <summary>
    /// Flags determining share mode desired when requesting a volume object accessor.
    /// </summary>
    /// <remarks>
    /// Mirrors System.IO.FileShare, though full match is not granted/intended necessarilly.
    /// </remarks>
    [Flags]
    public enum VoShareModeX
    {
        None = 0,
        Read = 1,
        Write = 2,
        Delete = 4,
        Any = Read | Write | Delete,
    }
}