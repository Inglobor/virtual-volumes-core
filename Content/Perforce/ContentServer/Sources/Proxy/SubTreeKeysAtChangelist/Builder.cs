using Microsoft.Extensions.Logging;

using Perforce.P4;

using System;
using System.Net.Http.Json;

using WW.Common.IO;
using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Monolithic;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist
{
    /// <summary>
    /// Constructs instance of a source.
    /// </summary>
    public class Builder
    {
        public static Monolithic.Source? ConstructSource(ILogger logger, IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string path, ulong changelist, string proxyUrl, KeyQueryMode mode, CancellationToken cancellationToken)
        {
            string? rootPath = path;

            using HttpClient client = new();

            KeysRequest request = new() { DepotPath = path, Revision = changelist, IsRecursive = true, IsPlainPath = (mode == KeyQueryMode.Path) };
            KeysResponse? res = null;

            try
            {
                ConfigureHttpClient(client);

                Task<HttpResponseMessage> postRequest = client.PostAsJsonAsync($"{proxyUrl}/api/v1/keys", request, cancellationToken);

                postRequest.Wait(cancellationToken);

                if (postRequest.IsCanceled)
                {
                    return null;
                }

                HttpResponseMessage response = postRequest.Result;

               Task<KeysResponse?> keysResponse = response.Content.ReadFromJsonAsync<KeysResponse>(cancellationToken: cancellationToken);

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

                dirNode.AddRuntimeNode(objectName, new RuntimeFileNode(objectName.Name, keyEntry.LbrPath, keyEntry.LbrRevision));
            }

            return new Monolithic.Source(serverUrl, changelist, mode == KeyQueryMode.Stream ? String.Empty : rootPath, root);
        }

        public static Monolithic.Source? ConstructWorkspaceSource(ILogger logger, IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string path, ulong changelist, string proxyUrl, CancellationToken cancellationToken)
        {
            string? rootPath = path;

            using HttpClient client = new();

            KeysRequest request = new() { DepotPath = path, WorkspaceName = path, Revision = changelist, IsRecursive = true, IsPlainPath = false, IsWorkspace = true };
            WorkspaceKeysResponse? res = null;

            try
            {
                ConfigureHttpClient(client);

                Task<HttpResponseMessage> postRequest = client.PostAsJsonAsync($"{proxyUrl}/api/v1/workspace_keys", request, cancellationToken);

                postRequest.Wait(cancellationToken);

                if (postRequest.IsCanceled)
                {
                    return null;
                }

                HttpResponseMessage response = postRequest.Result;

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

                dirNode.AddRuntimeNode(objectName, new RuntimeFileNode(objectName.Name, keyEntry.LbrPath, keyEntry.LbrRevision));
            }

            rootPath = null;

            return new Monolithic.Source(serverUrl, changelist, rootPath, root);
        }

        private static void ConfigureHttpClient(HttpClient client)
        {
            // TODO: Some sort of settings
            TimeSpan httpQueryTimeout = TimeSpan.FromMinutes(5);

            client.Timeout = httpQueryTimeout;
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
    }
}
