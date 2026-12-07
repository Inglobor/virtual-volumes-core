using Microsoft.Extensions.Logging;

using System.Text.Json;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Serialization;
using WW.VV.Content.Perforce.Common;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented
{
    public class CacheableContentSourceFactory : ICacheableContentSourceFactory
    {
        private readonly ILogger m_Logger;
        private readonly KeysAtChangelistCsDescriptor m_Descriptor;

        public CacheableContentSourceFactory(KeysAtChangelistCsDescriptor descriptor, ILogger logger)
        {
            m_Descriptor = descriptor;
            m_Logger = logger;
        }

        public string GetSourceIdentification()
        {
            return $"{m_Descriptor.Name ?? string.Empty} (fragmented proxy-based? sub-tree keys)";
        }

        public string GetSourceDetails()
        {
            return $"Fragmented proxy-based? sub-tree keys: {m_Descriptor.Path} at {m_Descriptor.Changelist} ({m_Descriptor.Mode})";
        }

        public CacheKey GetLeaseKey(ContentSourceDescriptorBase baseDesc)
        {
            if (baseDesc is not KeysAtChangelistCsDescriptor desc)
            {
                throw new InvalidCastException();
            }

            PseudoKeyTmp1 baseKey = new()
            {
                Server = desc.Server,
                User = desc.User,
                DepotPath = desc.Path,
                Revision = desc.Changelist,
                Tag = "SubTreeKeysAtChangelist"
            };

            return UnbufferedDiskContentCache2.CreateCacheKey(baseKey);
        }

        public IContentSource? GetSourceFromLease(IContentApi api, ITmpCsRequestContext context, CacheContentLease lease)
        {
            return Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented.Source.FromStore(context, lease);
        }

        public IContentSource? CreateSource(IContentApi api, ITmpCsRequestContext context, ContentSourceDescriptorBase baseDesc, CacheContentLease? lease, ILogger logger, CancellationToken cancellationToken)
        {
            if (baseDesc is not KeysAtChangelistCsDescriptor desc)
            {
                throw new InvalidCastException();
            }

            var monoSource = WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Builder.ConstructSource(m_Logger, api, context.ObjectNameProvider, desc.Server, desc.User, desc.Path, desc.Changelist, desc.ProxyUrl, desc.Mode, cancellationToken);

            if (monoSource == null)
            {
                return null;
            }

            if (lease == null)
            {
                return monoSource;
            }

            (Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented.SourceDescriptor desc1, List<Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented.FragmentDescriptor>? nodes) = monoSource.ToDescriptor2();

            ObjectSerializer.SerializeToJson(desc1, Path.Combine(lease.Root, "desc.json.gz"), new()
            {
                Compressed = true,
                IgnoreDefaultValues = true,
                Converters = [new WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.RuntimeFileNodeDescriptorJsonConverter()]
            });

            if (nodes != null)
            {
                foreach (var node in nodes)
                {
                    ObjectSerializer.SerializeToJson(node.Dir, Path.Combine(lease.Root, node.ID.ToString()), new()
                    {
                        Compressed = true,
                        IgnoreDefaultValues = true,
                    });
                }
            }

            return GetSourceFromLease(api, context, lease);
        }
    }
}
