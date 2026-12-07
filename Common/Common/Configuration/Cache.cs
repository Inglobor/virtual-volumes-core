namespace WW.VV.Common.Configuration
{
    /// <summary>
    /// Defines cache-related configurables.
    /// </summary>
    public class Cache
    {
        /// <summary>
        /// Minimal granted size of cache blocks for fixed-size block cache. (Cache block may be allocated larger but clients should always assume this value as the size.)
        /// </summary>
        public uint BlockSize { get; init; } = 4096;

        /// <summary>
        /// Maximum allowed number of cache blocks to allocate.
        /// </summary>
        public uint BlockCount { get; init; } = 4096;
    }
}
