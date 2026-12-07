using Microsoft.Extensions.Logging;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;

namespace WW.VV.Content.Perforce.ContentServer
{
    public interface ICacheableContentSourceFactory
    {
        CacheKey GetLeaseKey(ContentSourceDescriptorBase baseDesc);
        IContentSource? GetSourceFromLease(IContentApi api, ITmpCsRequestContext context, CacheContentLease lease);
        IContentSource? CreateSource(IContentApi api, ITmpCsRequestContext context, ContentSourceDescriptorBase baseDesc, CacheContentLease? lease, ILogger logger, CancellationToken cancellationToken);
        string GetSourceIdentification();
        string GetSourceDetails();
    }
}