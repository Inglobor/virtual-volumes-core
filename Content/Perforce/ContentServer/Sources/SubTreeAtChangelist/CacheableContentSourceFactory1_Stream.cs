using Microsoft.Extensions.Logging;

using System.Text.Json;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Serialization;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented;
using WW.VV.Content.Perforce.Common;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist
{
    class CacheableContentSourceFactory1_Stream : ICacheableContentSourceFactory
    {
        private readonly StreamAtChangeListCsDescriptor m_Descriptor;

        public CacheableContentSourceFactory1_Stream(StreamAtChangeListCsDescriptor descriptor)
        {
            m_Descriptor = descriptor;
        }

        public string GetSourceIdentification()
        {
            return $"{m_Descriptor.Name ?? string.Empty} (stream sub-tree at changelist)";
        }

        public string GetSourceDetails()
        {
            return $"Stream sub-tree at changelist: {m_Descriptor.StreamPath} at {m_Descriptor.Revision}";
        }

        public CacheKey GetLeaseKey(ContentSourceDescriptorBase baseDesc)
        {
            if (baseDesc is not StreamAtChangeListCsDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            PseudoKeyTmp1 baseKey = new()
            {
                Server = descriptor.Server,
                User = descriptor.User,
                DepotPath = descriptor.StreamPath,
                Revision = descriptor.Revision
            };

            return UnbufferedDiskContentCache2.CreateCacheKey(baseKey);
        }

        public IContentSource? GetSourceFromLease(IContentApi api, ITmpCsRequestContext context, CacheContentLease lease)
        {
            return Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Fragmented.Source.FromStore(context, lease);
        }

        public IContentSource? CreateSource(IContentApi api, ITmpCsRequestContext context, ContentSourceDescriptorBase baseDesc, CacheContentLease? lease, ILogger logger, CancellationToken cancellationToken)
        {
            if (baseDesc is not StreamAtChangeListCsDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            var monoSource = WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Builder.ConstructStreamSource(api, context.ObjectNameProvider, descriptor.Server, descriptor.User, descriptor.Tickets, descriptor.TrustFile, descriptor.StreamPath, descriptor.Revision, cancellationToken);

            if (monoSource == null)
            {
                return null;
            }

            if (lease == null)
            {
                return monoSource;
            }

            (Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Fragmented.SourceDescriptor desc, List<FragmentDescriptor>? nodes) = monoSource.ToDescriptor2();

            ObjectSerializer.SerializeToJson(desc, Path.Combine(lease.Root, "desc.json.gz"), new()
            {
                Compressed = true,
                IgnoreDefaultValues = true,
                Converters = [new Api.Managed.Sources.Content.FileNodeDescriptorJsonConverter()]
            });

            if (nodes != null)
            {
                foreach (var node in nodes)
                {
                    ObjectSerializer.SerializeToJson(node.Dir, Path.Combine(lease.Root, node.ID.ToString()), new()
                    {
                        Compressed = true,
                        IgnoreDefaultValues = true,
                        Converters = [new Api.Managed.Sources.Content.FileNodeDescriptorJsonConverter()]
                    });
                }
            }

            return GetSourceFromLease(api, context, lease);
        }
    }
}
