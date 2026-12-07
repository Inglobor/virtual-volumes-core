using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

using WW.VV.Common.Cache2;
using WW.VV.Common.Paths;
using WW.VV.Common.Serialization;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Static.Fragmented
{
    /// <summary>
    /// Sub-tree content source for specific changelist, with content fragmented to provide more efficient content management.
    /// </summary>
    public class Source : IFragmentedContentSource, IStructuralContentSource
    {
        public string ServerAndPort => m_BaseData.ServerUrl;

        public string? Root => m_BaseData.WorkspaceName;
        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.StructuralInformation;

        private Fragmented.SourceDescriptor m_BaseData;

        private Source(Fragmented.SourceDescriptor baseData, CacheContentLease lease)
        {
            m_BaseData = baseData;
            m_Lease = lease;
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, List<IP4FileSystemObjectInfo> objects)
        {
            // Looks like I'm being asked for something from my local content, translate the remainder of the path to segments and find the sub-path.
            string[] segments = (depotPath == null) ? Array.Empty<string>() : depotPath.Split('/', StringSplitOptions.RemoveEmptyEntries);

            RuntimeDirectoryNode subNode = m_Content.FindChildByPath(context, segments.Select(s => context.ObjectNameProvider.GetCanonicName(s).Canonic).ToArray(), 0, this, logger);

            if (subNode == null)
            {
                return false;
            }

            subNode.CollectObjects(objects, Root, logger);

            return true;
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
                Converters = [new Content.Perforce.Api.Managed.Sources.Content.FileNodeDescriptorJsonConverter()]
            });

            if (desc == null)
            {
                return null;
            }

            Source source = new Source(desc, lease) { m_StoreRoot = storeRoot };

            if (desc.ContentId == null)
            {
                return source;
            }

            var wrapper = source.LoadNodeById(context, desc.ContentId.Value);

            source.m_Nodes[wrapper.Id] = wrapper;
            source.m_Content = wrapper.Node;

            return source;
        }

        private Dictionary<uint, InnerNodeWrapper> m_Nodes = new();
        private RuntimeDirectoryNode? m_Content;
        private SourceDescriptor desc;
        private CacheContentLease m_Lease;

        class InnerNodeWrapper
        {
            public uint Id { get; set; }
            public RuntimeDirectoryNode Node { get; set; }
        }

        private InnerNodeWrapper LoadNodeById(ITmpCsRequestContext context, uint id)
        {
            string descPath = Path.Combine(m_StoreRoot, id.ToString());

            DirectoryNodeDescriptor? desc = ObjectSerializer.DeserializeFromJson<DirectoryNodeDescriptor>(Path.Combine(m_StoreRoot, id.ToString()), new()
            {
                Compressed = true,
                IgnoreDefaultValues = true,
                Converters = [new Content.Perforce.Api.Managed.Sources.Content.FileNodeDescriptorJsonConverter(), new Content.Perforce.Api.Managed.Sources.Content.Fragmented.DirectoryNodeDescriptorJsonConverter()]
            });

            if (desc == null)
            {
                throw new InvalidOperationException();
            }

            RuntimeDirectoryNode root = RuntimeDirectoryNode.FromDescriptor(context.ObjectNameProvider, desc.Value);

            return new InnerNodeWrapper() { Id = id, Node = root };
        }

        public RuntimeDirectoryNode GetFragment(ITmpCsRequestContext context, uint fragmentId)
        {
            lock (m_Nodes)
            {
                if (m_Nodes.TryGetValue(fragmentId, out var node))
                {
                    return node.Node;
                }

                var wrapper = LoadNodeById(context, fragmentId);

                m_Nodes[fragmentId] = wrapper;

                return wrapper.Node;
            }
        }

        public bool GetFileContent(ITmpCsRequestContext context, string depotPath, uint fileRevision, ContentKey? contentKey, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength)
        {
            throw new NotSupportedException();
        }

        private bool m_DisposedValue;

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
}
