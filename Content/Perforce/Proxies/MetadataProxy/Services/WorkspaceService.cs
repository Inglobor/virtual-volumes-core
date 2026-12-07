
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Threading;

using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;

namespace WW.VV.Content.Perforce.Proxies.MetadataProxy.Services
{
    /// <summary>
    /// Implements workspace-oriented queries ~ layout etc.
    /// </summary>
    public class WorkspaceService : IDisposable
    {
        private readonly ILogger<WorkspaceService> m_Logger;
        private bool m_DisposedValue;

        private readonly ProxySettings m_Settings;
        private readonly FileMetadataService m_FileMetadataService;

        private readonly CancellationTokenSource m_CancellationTokenSource = new();

        public WorkspaceService(ILogger<WorkspaceService> logger, IOptions<ProxySettings> settings, FileMetadataService fileMetadataService)
        {
            m_Logger = logger;
            m_Settings = settings.Value;
            m_FileMetadataService = fileMetadataService;
        }

        public MemoryStream? GetRawLayout([FromBody] WorkspaceInformationRequest request)
        {
            WW.VV.Layers.Perforce.Workspace.ContentSources.Static.Monolithic.SourceDescriptor? descriptor = GetLayout(request);

            if (descriptor == null)
            {
                return null;
            }

            string json = JsonSerializer.Serialize(descriptor);
            byte[] jsonBytes = Encoding.UTF8.GetBytes(json);
            var output = new MemoryStream();

            using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                gzip.Write(jsonBytes, 0, jsonBytes.Length);
            }

            output.Position = 0;

            return output;
        }

        public WW.VV.Layers.Perforce.Workspace.ContentSources.Static.Monolithic.SourceDescriptor? GetLayout(WorkspaceInformationRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.WorkspaceName))
            {
                m_Logger.LogError("Cannot service workspace layout request for invalid workspace name");

                return null;
            }

            var source = WW.VV.Layers.Perforce.Workspace.ContentSources.Static.Builder.ConstructSourceDirectly(m_FileMetadataService.ContentApi, new DefaultObjectNameProvider(), m_Settings.P4Server, m_Settings.P4User, m_Settings.P4Tickets, m_Settings.P4Trust, request.WorkspaceName, m_CancellationTokenSource.Token);

            if (source == null)
            {
                if (m_CancellationTokenSource.IsCancellationRequested == false)
                {
                    m_Logger.LogError("Cannot service workspace layout request for workspace {Name}: source construction failed", request.WorkspaceName);
                }

                return null;
            }

            return source.ToDescriptor();
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    m_CancellationTokenSource.Cancel();
                    m_CancellationTokenSource.Dispose();
                }

                m_DisposedValue = true;
            }
        }

        public void Dispose()
        {
            m_Logger.LogInformation("Disposing service {Service}", nameof(WorkspaceService));

            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        internal WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.Monolithic.SourceDescriptor? GetSizes(WorkspaceInformationRequest request)
        {
            bool result = m_FileMetadataService.ContentApi.GetWorkspaceSizes(m_Settings.P4Server, m_Settings.P4User, m_Settings.P4Tickets, m_Settings.P4Trust, request.WorkspaceName, null, out IDepotDirectoryNode4? node, CancellationToken.None);

            if (node == null)
            {
                return null;
            }

            var nameBuilder = new DefaultObjectNameProvider();

            WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.SourceDirectoryNodeStub stub = new WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.SourceDirectoryNodeStub(nameBuilder, node);

            var source = new WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.Monolithic.Source(m_Settings.P4Server, request.WorkspaceName, stub.ToRuntimeNode(nameBuilder) as WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.Monolithic.RuntimeDirectoryNode);

            return source.ToDescriptor();
        }
    }
}
