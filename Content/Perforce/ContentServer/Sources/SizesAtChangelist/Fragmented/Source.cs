using Microsoft.Extensions.Logging;

using Perforce.P4;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Common.Serialization;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist
{
    /// <summary>
    /// Provides size information on files in range of interest. Content in source is organized according to depot paths.
    /// </summary>
    public class Source : IFileInfoContentSource
    {
        public string ServerAndPort => m_BaseData.ServerUrl;

        public string? Root => throw new InvalidOperationException();

        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.FileSizeInformation;

        private SourceDescriptor m_BaseData;
        private IDisposable m_Lease;
        private bool m_DisposedValue;

        private Source(SourceDescriptor baseData, IDisposable lease)
        {
            m_Lease = lease;
            m_BaseData = baseData;
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, [NotNullWhen(true)] out IP4FileInfo? node)
        {
            // Looks like I'm being asked for something from my local content, translate the remainder of the path to segments and find the sub-path.
            string[] segments = depotPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            Api.Managed.Sources.DummyP4FileInfo? subNode = m_Content.FindChildByPath(context, segments.Select(s => context.ObjectNameProvider.GetCanonicName(s).Canonic).ToArray(), 0, this, logger);

            node = subNode;

            return (node != null);
        }

        private string m_StoreRoot;

        public static Source? FromStore(ITmpCsRequestContext context, CacheContentLease lease)
        {
            string storeRoot = lease.Root;

            // Load descriptor and root node
            SourceDescriptor? desc = ObjectSerializer.DeserializeFromJson<SourceDescriptor>(Path.Combine(lease.Root, "desc.json.gz"), new()
            {
                Compressed = true,
                IgnoreDefaultValues = true,
                Converters = [new RuntimeFileNodeDescriptorJsonConverter()]
            });

            if (desc == null)
            {
                return null;
            }

#warning TODO: Make this init all members in construction with pre-loaded root?
            Source source = new(desc, lease) { m_StoreRoot = storeRoot };

            if (desc.ContentId == null)
            {
                return source;
            }

            var wrapper = LoadNodeById(context, storeRoot, desc.ContentId.Value);

            source.m_Nodes[wrapper.Id] = wrapper;
            source.m_Content = wrapper.Node;

            return source;
        }

        private Dictionary<uint, InnerNodeWrapper> m_Nodes = new();
        private RuntimeDirectoryNode? m_Content;

        class InnerNodeWrapper
        {
            public uint Id { get; set; }
            public RuntimeDirectoryNode Node { get; set; }
        }

        private static InnerNodeWrapper LoadNodeById(ITmpCsRequestContext context, string rootPath, uint id)
        {
            DirectoryNodeDescriptor? desc = ObjectSerializer.DeserializeFromJson<DirectoryNodeDescriptor>(Path.Combine(rootPath, id.ToString()), new()
            {
                Compressed = true,
                IgnoreDefaultValues = true,
                Converters = [new RuntimeFileNodeDescriptorJsonConverter(), new DirectoryNodeDescriptorJsonConverter()]
            });

            if (desc == null)
            {
                throw new InvalidOperationException();
            }

            RuntimeDirectoryNode root = RuntimeDirectoryNode.FromDescriptor(context.ObjectNameProvider, desc.Value);

            return new InnerNodeWrapper() { Id = id, Node = root };
        }

        internal RuntimeDirectoryNode GetFragment(ITmpCsRequestContext context, uint fragmentId)
        {
            lock (m_Nodes)
            {
                if (m_Nodes.TryGetValue(fragmentId, out var node))
                {
                    return node.Node;
                }

                var wrapper = LoadNodeById(context, m_StoreRoot, fragmentId);

                m_Nodes[fragmentId] = wrapper;

                return wrapper.Node;
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    m_Lease.Dispose();
                    m_Lease = null!;
                }

                m_DisposedValue = true;
            }
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }

    class CacheableContentSourceFactory1_Sizes : ICacheableContentSourceFactory
    {
        private readonly StreamSizesAtChangeListCsDescriptor m_Descriptor;

        public CacheableContentSourceFactory1_Sizes(StreamSizesAtChangeListCsDescriptor descriptor)
        {
            m_Descriptor = descriptor;
        }

        public string GetSourceIdentification()
        {
            return $"{m_Descriptor.Name ?? string.Empty} (stream sizes at changelist)";
        }

        public string GetSourceDetails()
        {
            return $"Stream sizes at changelist: {m_Descriptor.StreamPath} at {m_Descriptor.Revision}";
        }

        public CacheKey GetLeaseKey(ContentSourceDescriptorBase baseDesc)
        {
            if (baseDesc is not StreamSizesAtChangeListCsDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            PseudoKeyTmp1 baseKey = new()
            {
                Server = descriptor.Server,
                User = descriptor.User,
                DepotPath = descriptor.StreamPath,
                Revision = descriptor.Revision,
                Tag = "StreamSizes"
            };

            return UnbufferedDiskContentCache2.CreateCacheKey(baseKey);
        }

        public IContentSource? GetSourceFromLease(IContentApi api, ITmpCsRequestContext context, CacheContentLease lease)
        {
            return WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Source.FromStore(context, lease);
        }

        public IContentSource? CreateSource(IContentApi api, ITmpCsRequestContext context, ContentSourceDescriptorBase baseDesc, CacheContentLease? lease, ILogger logger, CancellationToken cancellationToken)
        {
            if (baseDesc is not StreamSizesAtChangeListCsDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            var monoSource = WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Builder.ConstructStreamSource(api, context.ObjectNameProvider, descriptor.Server, descriptor.User, descriptor.Tickets, descriptor.TrustFile, descriptor.StreamPath, descriptor.Revision, cancellationToken);

            if (monoSource == null)
            {
                return null;
            }

            if (lease == null)
            {
                return monoSource;
            }

            (Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented.SourceDescriptor desc, List<Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented.FragmentDescriptor>? nodes) = monoSource.ToDescriptor2();

            ObjectSerializer.SerializeToJson(desc, Path.Combine(lease.Root, "desc.json.gz"), new()
            {
                Compressed = true,
                IgnoreDefaultValues = true,
                Converters = [new WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.RuntimeFileNodeDescriptorJsonConverter()]
            });

            if (nodes != null)
            {
                foreach (var node in nodes)
                {
                    ObjectSerializer.SerializeToJson(node.Dir, Path.Combine(lease.Root, node.ID.ToString()), new()
                    {
                        Compressed = true,
                        IgnoreDefaultValues = true,
                        Converters = [new WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.RuntimeFileNodeDescriptorJsonConverter()]
                    });
                }
            }

            return GetSourceFromLease(api, context, lease);
        }
    }
}
