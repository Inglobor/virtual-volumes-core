using Microsoft.Extensions.Logging;

using System.IO.Compression;
using System.Text.Json;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Serialization;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Fragmented;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Static;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Keys
{
    public class Factory : ICacheableContentSourceFactory
    {
        private readonly ILogger m_Logger;
        private readonly KeysAtChangelistCsDescriptor m_Descriptor;

        public Factory(KeysAtChangelistCsDescriptor desc, ILogger logger)
        {
            m_Descriptor = desc;
            m_Logger = logger;
        }

        public string GetSourceIdentification()
        {
            return $"{m_Descriptor.Name ?? string.Empty} (workspace sub-tree keys)";
        }

        public string GetSourceDetails()
        {
#warning Changelist semantics???
            return $"Workspace sub-tree keys: {m_Descriptor.Path} at {m_Descriptor.Changelist}";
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
                WorkspaceName = desc.Path,
                Tag = "WorkspaceKeys"
            };

            return UnbufferedDiskContentCache2.CreateCacheKey(baseKey);
        }

        public IContentSource? GetSourceFromLease(IContentApi api, ITmpCsRequestContext context, CacheContentLease lease)
        {
            return Source.FromStore(context, lease);
        }

        public IContentSource? CreateSource(IContentApi api, ITmpCsRequestContext context, ContentSourceDescriptorBase baseDesc, CacheContentLease? lease, ILogger logger, CancellationToken cancellationToken)
        {
            if (baseDesc is not KeysAtChangelistCsDescriptor desc)
            {
                throw new InvalidCastException();
            }

            var monoSource = Builder.ConstructSource(m_Logger, api, context.ObjectNameProvider, desc.Server, desc.User, desc.Path, desc.Changelist, desc.ProxyUrl, cancellationToken, desc.RequestTimeout);

            if (monoSource == null)
            {
                return null;
            }

            if (lease == null)
            {
                return monoSource;
            }

            (SourceDescriptor desc1, List<FragmentDescriptor>? nodes) = monoSource.ToDescriptor2();

            string descFilePath = Path.Combine(lease.Root, "desc.json.gz");

            ObjectSerializer.SerializeToJson(desc1, descFilePath, new()
            {
                IgnoreDefaultValues = true,
                Converters = [new Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.RuntimeFileNodeDescriptorJsonConverter()],
                Compressed = true
            });

            if (nodes != null)
            {
                foreach (var node in nodes)
                {
                    string nodeFilePath = Path.Combine(lease.Root, node.ID.ToString());

                    ObjectSerializer.SerializeToJson(node.Dir, nodeFilePath, new()
                    {
                        IgnoreDefaultValues = true,
                        Compressed = true
                    });
                }
            }

            return GetSourceFromLease(api, context, lease);
        }
    }
}
