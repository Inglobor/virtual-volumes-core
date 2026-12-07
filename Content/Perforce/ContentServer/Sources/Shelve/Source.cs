using Microsoft.Extensions.Logging;

using Perforce.P4;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

using WW.VV.Common.Paths;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Shelve
{
    /// <summary>
    /// Represents content of a P4 hierarchy at specific changelist.
    /// </summary>
    public class Source : IStructuralContentSource
    {
        private string m_ServerUrl;
        private ulong m_Changelist;
        private string m_RootPath;

        private RuntimeDirectoryNode m_Content;

        private Source(string serverUrl, ulong changelist, string rootPath)
        {
            m_ServerUrl = serverUrl;
            m_Changelist = changelist;
            m_RootPath = rootPath;
        }

        internal Source(string serverUrl, ulong changelist, string rootPath, RuntimeDirectoryNode content)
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

            node.m_Content = RuntimeDirectoryNode.FromDescriptor(nameBuilder, descriptor.Content);

            return node;
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, List<IP4FileSystemObjectInfo> objects)
        {
            // TODO: Do I care about case?
            if (depotPath.StartsWith(m_RootPath, StringComparison.OrdinalIgnoreCase) == false)
            {
                return false;
            }

            // Looks like I'm being asked for something from my local content, translate the remainder of the path to segments and find the sub-path.
            string[] segments = depotPath.Substring(m_RootPath.Length).Split('/', StringSplitOptions.RemoveEmptyEntries);
            RuntimeDirectoryNode? subNode = m_Content.FindChildByPath(segments.Select(s => context.ObjectNameProvider.GetCanonicName(s).Canonic).ToArray(), 0);

            if (subNode == null)
            {
                return false;
            }

            subNode.CollectObjects(objects, Root, logger);

            return true;
        }

        private bool disposedValue;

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
