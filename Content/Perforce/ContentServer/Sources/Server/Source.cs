using Microsoft.Extensions.Logging;

using Perforce.P4;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Common;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Server
{
    /// <summary>
    /// Represents content of a content server.
    /// </summary>
    public class Source : IFileContentSource
    {
        private string m_ServerUrl;
        private ulong m_Changelist;
        private string m_RootPath;

        private ConnectionConfiguration m_ConnectionConfiguration;

        private ILowLevelContentServer m_Server;

        private Source(string serverUrl, ulong changelist, string rootPath, ILowLevelContentServer server)
        {
            m_ServerUrl = serverUrl;
            m_Changelist = changelist;
            m_RootPath = rootPath;
            m_ConnectionConfiguration = new ConnectionConfiguration() { ServerAddress = serverUrl };

            m_Server = server;
        }
        public string ServerAndPort => m_ServerUrl;

        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.FileContent;

        public string? Root => throw new NotImplementedException();

        public static Source? FromDescriptor(IObjectNameProvider nameBuilder, SourceDescriptor? descriptor, ILowLevelContentServer server)
        {
            if (descriptor == null)
            {
                return null;
            }

            Source node = new(descriptor.ServerUrl, descriptor.Changelist, descriptor.RootPath, server);

            // node.m_Content = RuntimeDirectoryNode.FromDescriptor(nameBuilder, descriptor.Content);

            return node;
        }

        public bool GetFileContent(ITmpCsRequestContext context, string depotPath, uint fileRevision, ContentKey? contentKey, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength, ulong fileSizeEstimate)
        {
            // throw new NotImplementedException();
            DepotObjectHandle handle = new() { ConnectionConfiguration = m_ConnectionConfiguration, DepotPath = depotPath, Revision = fileRevision, ContentKey = contentKey };

            // TODO: Where do I get the context from???
            return m_Server.GetFileContent(null, handle, buffer, offset, length, out bytesRead, minimalExpectedLength, fileSizeEstimate);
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
