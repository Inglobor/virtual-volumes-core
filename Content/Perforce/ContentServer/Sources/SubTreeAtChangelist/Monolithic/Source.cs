using Microsoft.Extensions.Logging;

using Perforce.P4;

using System.Diagnostics.CodeAnalysis;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented;
using WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Fragmented;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Monolithic
{
    /// <summary>
    /// Represents content of a P4 hierarchy at specific changelist.
    /// </summary>
    public partial class Source : IStructuralContentSource
    {
        private string m_ServerUrl;
        private ulong m_Changelist;
        private string m_RootPath;

        private Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode m_Content;

        private Source(string serverUrl, ulong changelist, string rootPath)
        {
            m_ServerUrl = serverUrl;
            m_Changelist = changelist;
            m_RootPath = rootPath;
        }

        internal Source(string serverUrl, ulong changelist, string rootPath, Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode content)
        {
            m_ServerUrl = serverUrl;
            m_Changelist = changelist;
            m_RootPath = rootPath;

            m_Content = content;

            // TODO: Validate the path
            //m_RootPath = PerforcePath.DirectoryPathWithSlash(rootPath);
        }

        public SourceDescriptor ToDescriptor()
        {
            return new SourceDescriptor()
            {
                ServerUrl = m_ServerUrl,
                Changelist = m_Changelist,
                RootPath = m_RootPath,
                Content = m_Content?.ToDescriptor()
            };
        }

        public (Fragmented.SourceDescriptor, List<FragmentDescriptor>?) ToDescriptor2()
        {
            if (m_Content == null)
            {
                return (new Fragmented.SourceDescriptor()
                {
                    ServerUrl = m_ServerUrl,
                    Changelist = m_Changelist,
                    RootPath = m_RootPath,

                    ContentId = null
                }, null);
            }

            List<FragmentDescriptor> nodes = new();
            uint rootId = m_Content.ToDescriptor2(nodes, 1024 * 128);

            return (new Fragmented.SourceDescriptor()
            {
                ServerUrl = m_ServerUrl,
                Changelist = m_Changelist,
                RootPath = m_RootPath,

                ContentId = rootId
            }, nodes);
        }

        public string ServerAndPort => m_ServerUrl;

        public string? Root => m_RootPath;
        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.StructuralInformation;

        public static Source? FromDescriptor(IObjectNameProvider nameBuilder, SourceDescriptor? descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            Source node = new(descriptor.ServerUrl, descriptor.Changelist, descriptor.RootPath);

            node.m_Content = Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode.FromDescriptor(nameBuilder, descriptor.Content);

            return node;
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, List<IP4FileSystemObjectInfo> objects)
        {
            if (depotPath.StartsWith(m_RootPath, StringComparison.OrdinalIgnoreCase) == false)
            {
                return false;
            }

            // I'm being asked for something from my local content, translate the remainder of the path to segments and find the sub-path.
            string[] segments = depotPath.Substring(m_RootPath.Length).Split('/', StringSplitOptions.RemoveEmptyEntries);
            Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode subNode = m_Content.FindChildByPath(segments.Select(s => context.ObjectNameProvider.GetName(s)).ToArray(), 0);

            subNode?.CollectObjects(objects, Root, logger);

            return true;
        }

        private bool m_DisposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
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