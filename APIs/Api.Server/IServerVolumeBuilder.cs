using WW.VV.Adapters.Common;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;

namespace WW.VV.Api.Server
{
    /// <summary>
    /// Configurables pertaining to volume executing in current process.
    /// </summary>
    public interface IServerVolumeBuilder: IVolumeBuilder
    {
        IObjectNameProvider? ObjectNameProvider { get; }

        IVolumeBuilder ConfigureLifetime(Action<Lifetime> action);
        IVolumeBuilder WithHost(Uri hostAddress);
        IVolumeBuilder WithClientTag(string clientTag);

        IVolumeBuilder WithP4ImageCache(bool enable);

        uint CacheBlockCount { get; }
        Cache CacheConfiguration { get; }

        Adapters.Common.IVirtualVolume BuildVolume();
        IVirtualVolume? TryGetVolumeForTag(string clientTag, TimeSpan? httpTimeout);
    }
}
