using Microsoft.Extensions.Logging;

using Perforce.P4;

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
using WW.VV.Content.Perforce.Common;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented
{
    /// <summary>
    /// Sub-tree content source for specific changelist, with content fragmented to provide more efficient content management.
    /// </summary>
    /// <remarks>
    /// Full depot path is expected when querying. Implementation maintains suffixes-only in its tree.
    /// </remarks>
    public class Source : IFileInfoContentSource
    {
        public string ServerAndPort => m_BaseData.ServerUrl;

        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.ContentKeys;

        private Fragmented.SourceDescriptor m_BaseData;
        private IDisposable m_Lease;
        private bool m_DisposedValue;

        private Source(Fragmented.SourceDescriptor baseData, IDisposable lease)
        {
            m_Lease = lease;
            m_BaseData = baseData;
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, [NotNullWhen(true)] out IP4FileInfo? node)
        {
            if (depotPath.StartsWith(m_BaseData.RootPath, StringComparison.OrdinalIgnoreCase) == false)
            {
                node = null;

                return false;
            }
            
            // I'm being asked for something from my local content, translate the remainder of the path to segments and find the sub-path.
            string[] segments = depotPath.Substring(m_BaseData.RootPath.Length).Split('/', StringSplitOptions.RemoveEmptyEntries);

            RuntimeDirectoryNode subNode = m_Content.FindChildByPath(context, segments.Select(s => context.ObjectNameProvider.GetName(s)).Take(segments.Length - 1).ToArray(), 0, this, logger);

            node = subNode.FindFileByName(context.ObjectNameProvider.GetName(segments.Last()));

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
            DirectoryNodeDescriptor? desc = ObjectSerializer.DeserializeFromJson<DirectoryNodeDescriptor>(Path.Combine(m_StoreRoot, id.ToString()), new()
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

                var wrapper = LoadNodeById(context, fragmentId);

                m_Nodes[fragmentId] = wrapper;

                return wrapper.Node;
            }
        }

        //public bool GetFileContent(ITmpCsRequestContext context, string depotPath, uint fileRevision, ContentKey? contentKey, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength)
        //{
        //    throw new NotSupportedException();
        //}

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
