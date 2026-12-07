using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Perforce.P4;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist;

namespace WW.VV.Content.Perforce.ContentServer.Sources
{
    /// <summary>
    /// Constructs layer instances given the configuration.
    /// </summary>
    /// <remarks>
    /// Supports construction of well-known layer types as well as registered types.
    /// </remarks>
    public class ContentSourceFactory: IContentSourceBuilder
    {
        public Content.Perforce.ContentServer.IContentServer? P4ContentServer { get; init; }
        public IContentApi? ContentApi { get; init; }
        public IObjectNameProvider? ObjectNameProvider { get; init; }
        public IUnbufferedDiskContentCache2? P4ImageCache { get; init; }

        public ILogger? Logger => m_Logger;

        public ContentSourceFactory(ILogger logger, Content.Perforce.ContentServer.IContentServer? p4ContentServer = null, IContentApi? contentApi = null, IObjectNameProvider? objectNameProvider = null, IUnbufferedDiskContentCache2? p4ImageCache = null)
        {
            m_Logger = logger;

            P4ContentServer = p4ContentServer;
            ContentApi = contentApi;
            P4ImageCache = p4ImageCache;
            ObjectNameProvider = objectNameProvider;
        }

        private readonly Dictionary<Type, IContentSourceTypeFactory> m_Factories = new();
        private readonly Dictionary<Type, IRemoteContentSourceTypeFactory> m_RemoteFactories = new();
        private readonly ILogger m_Logger;

        public void RegisterFactory(IContentSourceTypeFactory factory)
        {
            m_Factories.Add(factory.RegistrationType, factory);
        }

        public void RegisterFactory(IRemoteContentSourceTypeFactory factory)
        {
            m_RemoteFactories.Add(factory.RegistrationType, factory);
        }

        public static void CreateSourceUsingFactory(IVolumeContext context, ContentSourceDescriptorBase desc, IUnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent, ILogger logger, ICacheableContentSourceFactory factory)
        {
            CreateSourceUsingFactory(context, desc, p4ImageCache, RequireCachedContent, false, logger, factory);
        }

        public static void CreateSourceUsingFactory(IVolumeContext context, ContentSourceDescriptorBase desc, IUnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent, bool requireQueriedContent, ILogger logger, ICacheableContentSourceFactory factory)
        {
            logger.LogTrace("Creating content source for '{TypeName}'", desc.GetType().FullName);

            if (p4ImageCache == null)
            {
                logger.LogTrace("While creating content source '{TypeName}': not using image cache", desc.GetType().FullName);

                context.RegisterAsyncSource(factory, (api, context, cancellationToken) => factory.CreateSource(api, context, desc, null, logger, cancellationToken));

                return;
            }

            logger.LogTrace("While creating content source '{TypeName}': using image cache", desc.GetType().FullName);

            CacheKey key = factory.GetLeaseKey(desc);
            CacheContentLease? lease = p4ImageCache.TryGetLease(key);

            System.Diagnostics.Debug.Assert(RequireCachedContent == false || lease != null);

            if (lease != null)
            {
                if (requireQueriedContent == false)
                {
                    logger.LogTrace("While creating content source '{TypeName}': matching lease found in image cache", desc.GetType().FullName);

                    context.RegisterAsyncSource(factory, (api, context, cancellationToken) =>
                    {
                        IContentSource? source = null;

                        try
                        {
                            source = factory.GetSourceFromLease(api, context, lease);
                        }
                        finally
                        {
                            if (source == null)
                            {
                                p4ImageCache.InvalidateLease(lease);
                                lease.Dispose();
                            }
                        }

                        return source;
                    });

                    return;
                }

                // I need to requery the content - invalidate this lease
                logger.LogTrace("While creating content source '{TypeName}': invalidating existing lease due to re-query requirement", desc.GetType().FullName);

                p4ImageCache.InvalidateLease(lease);
                lease.Dispose();
            }
            else
            {
                logger.LogTrace("While creating content source '{TypeName}': matching lease not found in image cache", desc.GetType().FullName);
            }

            context.RegisterAsyncSource(factory, (api, context, cancellationToken) =>
            {
                using var scope = logger.BeginScope("Source {Source}", factory.GetType().FullName);

                var lease = p4ImageCache.CreateLease(key);
                IContentSource? source = factory.CreateSource(api, context, desc, lease, logger, cancellationToken);

                if (source == null)
                {
                    p4ImageCache.AbortLease(lease);
                    lease.Dispose();

                    if (cancellationToken.IsCancellationRequested)
                    {
                        logger.LogInformation("Aborted construction of `{Source}` source (cancelled)", "SubTreeKeysAtChangelist");
                    }
                    else
                    {
                        logger.LogError("Could not construct `{Source}` source", "SubTreeKeysAtChangelist");
                    }

                    return source;
                }

                p4ImageCache.CommitLease(lease);

                return source;
            });
        }

        public void RegisterSource(VolumeContext volumeContext, ContentSourceDescriptorBase descriptor, IUnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent)
        {
            if (m_Factories.TryGetValue(descriptor.GetType(), out IContentSourceTypeFactory? factory))
            {
                factory.CreateSource(this, volumeContext, descriptor, p4ImageCache, RequireCachedContent);

                return;
            }

            if (descriptor is KeysAtChangelistCsDescriptor source1)
            {
                CreateSourceUsingFactory(volumeContext, descriptor,p4ImageCache, RequireCachedContent, m_Logger, new WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented.CacheableContentSourceFactory(source1, Logger ?? NullLogger.Instance));
            }
            else if (descriptor is StreamSizesAtChangeListCsDescriptor source2)
            {
                CreateSourceUsingFactory(volumeContext, descriptor, p4ImageCache, RequireCachedContent, m_Logger, new CacheableContentSourceFactory1_Sizes(source2));
            }
            else if (descriptor is StreamAtChangeListCsDescriptor source3)
            {
                CreateSourceUsingFactory(volumeContext, descriptor, p4ImageCache, RequireCachedContent, m_Logger, new WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.CacheableContentSourceFactory1_Stream(source3));
            }
            else if (descriptor is SubTreeAtChangeListCsDescriptor source4)
            {
                CreateSourceUsingFactory(volumeContext, descriptor, p4ImageCache, RequireCachedContent, m_Logger, new WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.CacheableContentSourceFactory1_SubTree(source4));
            }
        }

        public void RegisterSource(VolumeContext volumeContext, RemoteContentSourceDescriptorBase descriptor)
        {
            if (m_RemoteFactories.TryGetValue(descriptor.GetType(), out IRemoteContentSourceTypeFactory? factory))
            {
                factory.CreateSource(this, volumeContext, descriptor);

                return;
            }

            throw new NotSupportedException("Requested remote source is not supported");
        }
    }
}
