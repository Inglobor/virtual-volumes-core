// using Perforce.P4;

using Microsoft.Extensions.Logging;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed.Sources;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content.Monolithic;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Static.Monolithic
{
    /// <summary>
    /// Represents content of a P4 hierarchy at specific changelist.
    /// </summary>
    public class Source : IStructuralContentSource
    {
        private string m_ServerUrl;
        private string m_User;
        private string m_WorkspaceName;

        private RuntimeDirectoryNode m_Content;
        private bool disposedValue;

        internal void SetServer(string serverAndPort)
        {
            m_ServerUrl = serverAndPort;
        }

        private Source(string serverUrl, string user, string workspaceName)
        {
            m_ServerUrl = serverUrl;
            m_User = user;
            m_WorkspaceName = workspaceName;
        }

        internal Source(string serverUrl, string user, string workspaceName, RuntimeDirectoryNode content)
        {
            m_ServerUrl = serverUrl;
            m_User = user;
            m_WorkspaceName = workspaceName;

            m_Content = content;
        }

        public SourceDescriptor ToDescriptor()
        {
            return new SourceDescriptor()
            {
                ServerUrl = m_ServerUrl,
                User = m_User,
                WorkspaceName = m_WorkspaceName,
                Content = m_Content?.ToDescriptor()
            };
        }

        public (Fragmented.SourceDescriptor, List<Content.Perforce.Api.Managed.Sources.Content.Fragmented.FragmentDescriptor>?) ToDescriptor2()
        {
            if (m_Content == null)
            {
                return (new Fragmented.SourceDescriptor()
                {
                    ServerUrl = m_ServerUrl,
                    User = m_User,
                    WorkspaceName = m_WorkspaceName,

                    ContentId = null
                }, null);
            }

            List<Content.Perforce.Api.Managed.Sources.Content.Fragmented.FragmentDescriptor> nodes = new();
            uint rootId = m_Content.ToDescriptor2(nodes, 1024 * 128);

            return (new Fragmented.SourceDescriptor()
            {
                ServerUrl = m_ServerUrl,
                User = m_User,
                WorkspaceName = m_WorkspaceName,

                ContentId = rootId
            }, nodes);
        }

        public string ServerAndPort => m_ServerUrl;

        public string? Root => m_WorkspaceName;
        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.StructuralInformation;

        public static Source? FromDescriptor(IObjectNameProvider nameBuilder, SourceDescriptor? descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            Source node = new(descriptor.ServerUrl, descriptor.User, descriptor.WorkspaceName);

            node.m_Content = RuntimeDirectoryNode.FromDescriptor(nameBuilder, descriptor.Content);

            return node;
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, List<IP4FileSystemObjectInfo> objects)
        {
            string[] segments = depotPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            RuntimeDirectoryNode? subNode = m_Content.FindChildByPath(segments.Select(s => context.ObjectNameProvider.GetCanonicName(s).Canonic).ToArray(), 0);

            if (subNode == null)
            {
                return false;
            }

            subNode.CollectObjects(objects, Root, logger);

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
