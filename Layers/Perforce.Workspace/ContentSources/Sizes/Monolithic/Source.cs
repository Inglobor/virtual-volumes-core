using Microsoft.Extensions.Logging;

using System.Text.Json;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.Fragmented;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.Monolithic
{
    /// <summary>
    /// Represents content of a P4 hierarchy at specific changelist.
    /// </summary>
    public partial class Source : IFileInfoContentSource
    {
        private string m_ServerUrl;
        private ulong m_Changelist;

        // TODO This is unneeded/wrong here?
        private string m_WorkspaceName;

        private RuntimeDirectoryNode m_Content;
        private bool disposedValue;

        internal void SetServer(string serverAndPort)
        {
            m_ServerUrl = serverAndPort;
        }

        private Source(string serverUrl, ulong changelist, string rootPath)
        {
            m_ServerUrl = serverUrl;
            m_Changelist = changelist;
            m_WorkspaceName = rootPath;
        }

        public Source(string serverUrl, string workspaceName, RuntimeDirectoryNode content)
        {
            m_ServerUrl = serverUrl;
            m_WorkspaceName = workspaceName;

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
                RootPath = m_WorkspaceName,
                Content = m_Content?.ToDescriptor(new())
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
                    RootPath = m_WorkspaceName,

                    ContentId = null
                }, (List<FragmentDescriptor>?)null);
            }

            List<FragmentDescriptor> nodes = new();
            uint rootId = m_Content.ToDescriptor2(nodes, 1024 * 128);

            return (new Fragmented.SourceDescriptor()
            {
                ServerUrl = m_ServerUrl,
                Changelist = m_Changelist,
                RootPath = m_WorkspaceName,

                ContentId = rootId
            }, nodes);
        }

        public string ServerAndPort => m_ServerUrl;

        public string? Root => m_WorkspaceName;

        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.FileSizeInformation;

        public static Source? FromDescriptor(IObjectNameProvider nameBuilder, SourceDescriptor? descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            Source node = new(descriptor.ServerUrl, descriptor.Changelist, descriptor.RootPath);

            node.m_Content = RuntimeDirectoryNode.FromDescriptor(nameBuilder, descriptor.Content);

            return node;
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, out IP4FileInfo? node)
        {
            // Looks like I'm being asked for something from my local content, translate the remainder of the path to segments and find the sub-path.
            // TODO: Sub-elements contain full path - now. This should be optimized (if possible/meaningful)!
            // string[] segments = (m_RootPath != null ? depotPath.Substring(m_RootPath.Length) : depotPath).Split('/', StringSplitOptions.RemoveEmptyEntries);
            string[] segments = depotPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            RuntimeFileNode subNode = m_Content.FindChildByPath(segments.Select(s => context.ObjectNameProvider.GetCanonicName(s).Canonic).ToArray(), 0);

            node = subNode;

            return true;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                }

                disposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
