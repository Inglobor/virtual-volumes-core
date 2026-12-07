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

namespace WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Fragmented
{
    /// <summary>
    /// Sub-tree content source for specific changelist and depot path prefix. Content tree is root depot path-relative.
    /// Content is fragmented to provide more efficient content management.
    /// </summary>
    public class Source : IFragmentedContentSource, IStructuralContentSource
    {
        public string ServerAndPort => m_BaseData.ServerUrl;

        public string? Root => m_BaseData.RootPath;
        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.StructuralInformation;

        private Fragmented.SourceDescriptor m_BaseData;
        private IDisposable m_Lease;

        private Source(Fragmented.SourceDescriptor baseData, CacheContentLease lease)
        {
            m_BaseData = baseData;
            m_Lease = lease;
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, List<IP4FileSystemObjectInfo> objects)
        {
            // TODO: Do I care about case?
            if ((m_BaseData.RootPath != null) && (depotPath.StartsWith(m_BaseData.RootPath, StringComparison.OrdinalIgnoreCase) == false))
            {
                return false;
            }

            // I'm being asked for something from my local content, translate the remainder of the path to segments and find the sub-path.
            string[] segments = (m_BaseData.RootPath == null ? depotPath : depotPath.Substring(m_BaseData.RootPath.Length)).Split('/', StringSplitOptions.RemoveEmptyEntries);

            RuntimeDirectoryNode subNode = m_Content.FindChildByPath(context, segments.Select(s => context.ObjectNameProvider.GetCanonicName(s).Canonic).ToArray(), 0, this, logger);

            if (subNode != null)
            {
                subNode.CollectObjects(objects, Root, logger);
            }

            return true;
        }

        private string m_StoreRoot;

        public static Source? FromStore(ITmpCsRequestContext context, CacheContentLease lease)
        {
            string storeRoot = lease.Root;

            // Load descriptor and root node
            Fragmented.SourceDescriptor? desc = ObjectSerializer.DeserializeFromJson<SourceDescriptor>(Path.Combine(storeRoot, "desc.json.gz"),  SourceDescriptor.GetSerializerOptions());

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

        class InnerNodeWrapper
        {
            public uint Id { get; set; }
            public RuntimeDirectoryNode Node { get; set; }
        }

        private InnerNodeWrapper LoadNodeById(ITmpCsRequestContext context, uint id)
        {
            string descPath = Path.Combine(m_StoreRoot, id.ToString());

            DirectoryNodeDescriptor? desc = ObjectSerializer.DeserializeFromJson<DirectoryNodeDescriptor>(descPath, DirectoryNodeDescriptor.GetSerializerOptions());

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
