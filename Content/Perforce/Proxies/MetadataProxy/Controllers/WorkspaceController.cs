using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text.Json;

using WW.Common;
using WW.Common.IO;
using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.Proxies.MetadataProxy.Services;
using WW.VV.Core;

namespace WW.VV.Content.Perforce.Proxies.MetadataProxy.Controllers
{
    /// <summary>
    /// Provides endpoints for metadata-oriented queries ~ canonical file sources etc.
    /// </summary>
    [ApiController]
    [Route("[controller]")]
    public class WorkspaceController : ControllerBase, IDisposable
    {
        private readonly ILogger<WorkspaceController> m_Logger;
        private bool m_DisposedValue;

        private readonly WorkspaceService m_WorkspaceService;
        private readonly ProxySettings m_Settings;
        private readonly FileMetadataService m_FileMetadataService;

        public WorkspaceController(ILogger<WorkspaceController> logger, IOptions<ProxySettings> settings, WorkspaceService workspaceService, FileMetadataService fileMetadataService)
        {
            m_Logger = logger;

            m_Settings = settings.Value;

            m_WorkspaceService = workspaceService;
            m_FileMetadataService = fileMetadataService;
        }

        [HttpGet]
        public string Get()
        {
            return "P4 metadata proxy service";
        }

        [HttpPost("/api/v1/workspace/layout")]
        public async Task<ActionResult> GetWorkspaceLayoutAsync([FromBody] WorkspaceInformationRequest request)
        {
            var descriptor = m_WorkspaceService.GetLayout(request);

            return await SendPayloadAsCompressedJsonAsync(descriptor);
        }

        private async Task<ActionResult> SendPayloadAsCompressedJsonAsync<PayloadType>(PayloadType? payload)
        {
            if (payload == null)
            {
                return Problem(statusCode: 500, detail: "P4 interop failed");
            }

            Response.ContentType = "application/octet-stream";

            await using var gzip = new GZipStream(Response.Body, CompressionLevel.Optimal, leaveOpen: true);

            JsonSerializerOptions options = WW.VV.Content.Perforce.Api.Managed.Sources.Content.JsonOptionsBuilder.Options();

            await JsonSerializer.SerializeAsync(gzip, payload, options);
            await gzip.FlushAsync();
            await Response.Body.FlushAsync();

            return new EmptyResult();
        }

        [HttpPost("/api/v1/workspace/sizes")]
        public async Task<ActionResult> GetWorkspaceSizesAsync([FromBody] WorkspaceInformationRequest request)
        {
            var descriptor = m_WorkspaceService.GetSizes(request);

            return await SendPayloadAsCompressedJsonAsync(descriptor);
        }

        [HttpPost("/api/v1/workspace/keys")]
        public async Task<ActionResult> GetWorkspaceKeysAsync([FromBody] WorkspaceInformationRequest request)
        {
            // TODO: The construction code should be unified with the source
            (ReturnValue result, WorkspaceKeysResponse? res) = m_FileMetadataService.GetWorkspacePathKeys(new() { WorkspaceName = request.WorkspaceName, IsRecursive = true, IsWorkspace = true });

            if (res?.Files == null)
            {
                // m_Logger.LogError("Failed to obtain key (source '{Type}') information from remote service: file set is empty", typeof(Monolithic.Source).FullName);

                return Problem(result.Message);
            }

            var nameBuilder = new DefaultObjectNameProvider();

            // The result I have here is flat struct, not a tree -- maybe it should be a tree? Api v2?
            // string rootNodePath = "//";
            string rootNodePath = ""; //??? 
            Dictionary<ReadOnlyMemory<char>, WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode> prefixLookup = new(new MemoryEqualityComparer<char>());
            WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode root = prefixLookup[rootNodePath.AsMemory()] = new WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode(string.Empty, new());

            foreach (var keyEntry in res.Files)
            {
                ReadOnlySpan<char> entryDirPath = Path.GetDirectoryName(keyEntry.DepotPath.AsSpan());
                ReadOnlySpan<char> entryFileName = Path.GetFileName(keyEntry.DepotPath.AsSpan());
                ReadOnlyMemory<char> currentDirPath = keyEntry.DepotPath.AsMemory().Slice(0, entryDirPath.Length);

                WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode dirNode = EnsureEntry(prefixLookup, currentDirPath, nameBuilder);
                ObjectName objectName = nameBuilder.GetName(entryFileName);

                dirNode.AddRuntimeNode(objectName, new WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.RuntimeFileNode(objectName.Name, keyEntry.Revision, keyEntry.LbrPath, keyEntry.LbrRevision));
            }

            var source = new WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.Source(m_Settings.P4Server, 0, null, root);

            var descriptor = source.ToDescriptor();


            return await SendPayloadAsCompressedJsonAsync(descriptor);
        }

        private static WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode EnsureEntry(Dictionary<ReadOnlyMemory<char>, WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode> prefixLookup, ReadOnlyMemory<char> currentDirPath, IObjectNameProvider nameBuilder)
        {
            if (prefixLookup.TryGetValue(currentDirPath, out WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode? node))
            {
                return node;
            }

            ReadOnlySpan<char> entryDirPath = PathExt.GetLogicalParentName(currentDirPath.Span);
            ReadOnlySpan<char> entryFileName = PathExt.GetLogicalFileName(currentDirPath.Span);

            WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode parent = EnsureEntry(prefixLookup, currentDirPath.Slice(0, entryDirPath.Length), nameBuilder);
            ObjectName name = nameBuilder.GetName(entryFileName);
            WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode current = new WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic.RuntimeDirectoryNode(name.Name, new());

            parent.AddRuntimeNode(name, current);
            prefixLookup[currentDirPath] = current;

            return current;
        }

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
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
