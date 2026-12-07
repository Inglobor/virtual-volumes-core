using Microsoft.Extensions.Logging;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;

namespace WW.VV.Content.Perforce.ContentServer.Sources
{
    public interface IContentSourceBuilder
    {
        IContentServer? P4ContentServer { get; init; }
        IContentApi? ContentApi { get; init; }
        IObjectNameProvider? ObjectNameProvider { get; init; }
        IUnbufferedDiskContentCache2? P4ImageCache { get; init; }

        ILogger? Logger { get; }

        void RegisterFactory(IContentSourceTypeFactory factory);
        void RegisterFactory(IRemoteContentSourceTypeFactory factory);
        void RegisterSource(VolumeContext volumeContext, ContentSourceDescriptorBase source, IUnbufferedDiskContentCache2? p4ImageCache, bool requireCachedContent);
        void RegisterSource(VolumeContext volumeContext, RemoteContentSourceDescriptorBase source);
    }
}