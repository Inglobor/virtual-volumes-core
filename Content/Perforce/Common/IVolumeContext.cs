using Microsoft.Extensions.Logging;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;

namespace WW.VV.Content.Perforce.ContentServer
{
    public interface IVolumeContext
    {
        public delegate IContentSource? ConstructSourceViaApiDelegate(IContentApi api, ITmpCsRequestContext context, CancellationToken cancellationToken);

        bool RegisterAsyncSource(ICacheableContentSourceFactory factory, ConstructSourceViaApiDelegate createSource);
        Task<bool> RegisterSourceAsync(ICacheableContentSourceFactory factory, ConstructSourceViaApiDelegate createSource);

        void RegisterSource(RemoteContentSourceDescriptorBase remoteSource);
        void RegisterSource(ContentSourceDescriptorBase source, IUnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent);

        void RegisterSource(IContentSource source);
        void RegisterSource(IRemoteContentSource source);
    }
}