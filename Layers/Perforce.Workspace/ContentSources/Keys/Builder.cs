using Microsoft.Extensions.Logging;

using System;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;

using WW.Common.IO;
using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic;

using static System.Runtime.InteropServices.JavaScript.JSType;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Keys
{
    /// <summary>
    /// Constructs instance of a source.
    /// </summary>
    public class Builder
    {
        public static Monolithic.Source? ConstructSource(ILogger logger, IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string workspaceName, ulong changelist, string proxyUrl, CancellationToken cancellationToken, TimeSpan? requestTimeout = null)
        {
            Monolithic.Source? source = ConstructSourceViaProxy(proxyUrl, nameBuilder, workspaceName, logger, cancellationToken, requestTimeout);

            if (source != null)
            {
                source.SetServer(serverUrl);

                return source;
            }

            return ConstructSourceDirectly(logger, api, nameBuilder, serverUrl, userName, workspaceName, changelist, proxyUrl, cancellationToken, requestTimeout);
        }

        private static Monolithic.Source? ConstructSourceDirectly(ILogger logger, IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string path, ulong changelist, string proxyUrl, CancellationToken cancellationToken, TimeSpan? requestTimeout = null)
        {
            string? rootPath = path;

            using HttpClient client = new();

            KeysRequest request = new() { DepotPath = path, WorkspaceName = path, Revision = changelist, IsRecursive = true, IsPlainPath = false, IsWorkspace = true };
            WorkspaceKeysResponse? res = null;

            try
            {
                ConfigureHttpClient(client, requestTimeout);

                Task<HttpResponseMessage> postRequest = client.PostAsJsonAsync($"{proxyUrl}/api/v1/workspace_keys", request, cancellationToken);

                postRequest.Wait(cancellationToken);

                if (postRequest.IsCanceled)
                {
                    return null;
                }

                HttpResponseMessage response = postRequest.Result;

                if (response.IsSuccessStatusCode == false)
                {
                    logger.LogError("Failed to obtain key (source '{Type}') information from remote service: response indicates request failure - {Response}", typeof(Monolithic.Source).FullName, response.StatusCode);

                    return null;
                }

                Task<WorkspaceKeysResponse?> keysResponse = response.Content.ReadFromJsonAsync<WorkspaceKeysResponse>(cancellationToken: cancellationToken);

                keysResponse.Wait(cancellationToken);

                if (keysResponse.IsCanceled)
                {
                    return null;
                }

                res = keysResponse.Result;

                if (res?.Files == null)
                {
                    logger.LogError("Failed to obtain key (source '{Type}') information from remote service: file set is empty", typeof(Monolithic.Source).FullName);

                    return null;
                }
            }
            catch (Exception error)
            {
                logger.LogError("Failed to obtain key (source '{Type}') information from remote service: {Error}", typeof(Monolithic.Source).FullName, error);

                return null;
            }

            // The result I have here is flat struct, not a tree -- maybe it should be a tree? Api v2?
            // string rootNodePath = "//";
            string rootNodePath = ""; //??? 
            Dictionary<ReadOnlyMemory<char>, RuntimeDirectoryNode> prefixLookup = new(new MemoryEqualityComparer<char>());
            RuntimeDirectoryNode root = prefixLookup[rootNodePath.AsMemory()] = new RuntimeDirectoryNode(string.Empty, new());

            foreach (var keyEntry in res.Files)
            {
                ReadOnlySpan<char> entryDirPath = Path.GetDirectoryName(keyEntry.DepotPath.AsSpan());
                ReadOnlySpan<char> entryFileName = Path.GetFileName(keyEntry.DepotPath.AsSpan());
                ReadOnlyMemory<char> currentDirPath = keyEntry.DepotPath.AsMemory().Slice(0, entryDirPath.Length);

                RuntimeDirectoryNode dirNode = EnsureEntry(prefixLookup, currentDirPath, nameBuilder);
                ObjectName objectName = nameBuilder.GetName(entryFileName);

                dirNode.AddRuntimeNode(objectName, new RuntimeFileNode(objectName.Name, keyEntry.Revision, keyEntry.LbrPath, keyEntry.LbrRevision));
            }

            rootPath = null;

            return new Monolithic.Source(serverUrl, changelist, rootPath, root);
        }

        private static void ConfigureHttpClient(HttpClient client, TimeSpan? requestTimeout)
        {
            if (requestTimeout.HasValue)
            {
                client.Timeout = requestTimeout.Value;
            }
        }

        private static RuntimeDirectoryNode EnsureEntry(Dictionary<ReadOnlyMemory<char>, RuntimeDirectoryNode> prefixLookup, ReadOnlyMemory<char> currentDirPath, IObjectNameProvider nameBuilder)
        {
            if (prefixLookup.TryGetValue(currentDirPath, out RuntimeDirectoryNode? node))
            {
                return node;
            }

            ReadOnlySpan<char> entryDirPath = PathExt.GetLogicalParentName(currentDirPath.Span);
            ReadOnlySpan<char> entryFileName = PathExt.GetLogicalFileName(currentDirPath.Span);

            RuntimeDirectoryNode parent = EnsureEntry(prefixLookup, currentDirPath.Slice(0, entryDirPath.Length), nameBuilder);
            ObjectName name = nameBuilder.GetName(entryFileName);
            RuntimeDirectoryNode current = new RuntimeDirectoryNode(name.Name, new());

            parent.AddRuntimeNode(name, current);
            prefixLookup[currentDirPath] = current;

            return current;
        }

        private static Monolithic.Source? ConstructSourceViaProxy(string proxyUrl, IObjectNameProvider nameBuilder, string workspaceName, ILogger logger, CancellationToken cancellationToken, TimeSpan? requestTimeout = null)
        {
#pragma warning disable VSTHRD002 // Avoid problematic synchronous waits
            return ConstructSourceViaProxyAsync(proxyUrl, nameBuilder, workspaceName, logger, cancellationToken, requestTimeout).Result;
#pragma warning restore VSTHRD002 // Avoid problematic synchronous waits
        }

        private static async Task<Monolithic.Source?> ConstructSourceViaProxyAsync(string proxyUrl, IObjectNameProvider nameBuilder, string workspaceName, ILogger logger, CancellationToken cancellationToken, TimeSpan? requestTimeout = null)
        {
            using HttpClient client = new();
            using MemoryStream decompressedPayload = new();

            try
            {
                ConfigureHttpClient(client, requestTimeout);

                WorkspaceInformationRequest request = new() { WorkspaceName = workspaceName };

                using HttpRequestMessage requestMessage = new(HttpMethod.Post, proxyUrl + $"/api/v1/workspace/keys");

                requestMessage.Content = JsonContent.Create(request, mediaType: null, null);

                using HttpResponseMessage responseMessage = await client.SendAsync(requestMessage, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

                if (responseMessage.IsSuccessStatusCode == false)
                {
                    return null;
                }

                using var content = await responseMessage.Content.ReadAsStreamAsync(cancellationToken);

                await using GZipStream decompressionStream = new(content, CompressionMode.Decompress);
                await decompressionStream.CopyToAsync(decompressedPayload, cancellationToken);
            }
            catch (Exception error)
            {
                logger.LogError("Failed to obtain layout information for source `{Name}` of type `{Type}` from remote service: {Error}", "TODO", typeof(Monolithic.Source).FullName, error);

                return null;
            }

            try
            {
                decompressedPayload.Position = 0;

                Monolithic.SourceDescriptor? desc = await JsonSerializer.DeserializeAsync<Monolithic.SourceDescriptor>(decompressedPayload, cancellationToken: cancellationToken);

                return Monolithic.Source.FromDescriptor(nameBuilder, desc);
            }
            catch (Exception error)
            {
                logger.LogError("Failed to deserialize layout information for source `{Name}` of type `{Type}` as received from remote service: {Error}", "TODO", typeof(Monolithic.Source).FullName, error);

                return null;
            }
        }
    }
}
