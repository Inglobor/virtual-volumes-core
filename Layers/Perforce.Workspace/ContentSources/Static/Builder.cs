using Microsoft.Extensions.Logging;

using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Security.Policy;
using System.Text.Json;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Common.Serialization;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources;
using WW.VV.Layers.Perforce.Workspace.Configuration;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Static
{
    /// <summary>
    /// Constructs instance of a source.
    /// </summary>
    public class Builder
    {
        public static Monolithic.Source? ConstructSource(IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string tickets, string? trustFile, string workspaceName, CancellationToken cancellationToken, ILogger? logger, string? proxyUrl = null, TimeSpan? requestTimeout = null)
        {
            if (proxyUrl != null)
            {
                Monolithic.Source? source = ConstructSourceViaProxy(proxyUrl, nameBuilder, workspaceName, logger, cancellationToken, requestTimeout);

                if (source != null)
                {
                    source.SetServer(serverUrl);

                    return source;
                }
            }

            return ConstructSourceDirectly(api, nameBuilder, serverUrl, userName, tickets, trustFile, workspaceName, cancellationToken);
        }

        public static Monolithic.Source? ConstructSourceDirectly(IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string tickets, string? trustFile, string workspaceName, CancellationToken cancellationToken)
        {
            bool result = api.GetWorkspaceContent(serverUrl, userName, tickets, trustFile, workspaceName, null, out IDepotDirectoryNode4? node, cancellationToken);

            if (node == null || cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            Content.Perforce.Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode resNode;

            resNode = SourceDirectoryNodeStub.TryConstruct3_Root(nameBuilder, node) ?? new WW.VV.Content.Perforce.Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode(nameBuilder, string.Empty, new Dictionary<string, RuntimeNodeBase>());

            return new Monolithic.Source(serverUrl, userName, workspaceName, resNode);
        }

        public static void FromDescriptor(IVolumeContext context0, LayoutContentSourceDescriptor descriptor, IUnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent, bool requireQueriedContent, ILogger? logger)
        {
            ContentSourceFactory.CreateSourceUsingFactory(context0, descriptor, p4ImageCache, RequireCachedContent, requireQueriedContent, logger, new CacheableContentSourceFactory(descriptor));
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

                using HttpRequestMessage requestMessage = new(HttpMethod.Post, proxyUrl + $"/api/v1/workspace/layout");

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

                Monolithic.SourceDescriptor? desc = await JsonSerializer.DeserializeAsync<Monolithic.SourceDescriptor>(decompressedPayload, options: WW.VV.Content.Perforce.Api.Managed.Sources.Content.JsonOptionsBuilder.Options(), cancellationToken: cancellationToken);

                return Monolithic.Source.FromDescriptor(nameBuilder, desc);
            }
            catch (Exception error)
            {
                logger.LogError("Failed to deserialize layout information for source `{Name}` of type `{Type}` as received from remote service: {Error}", "TODO", typeof(Monolithic.Source).FullName, error);

                return null;
            }
        }

        private static void ConfigureHttpClient(HttpClient client, TimeSpan? requestTimeout)
        {
            if (requestTimeout.HasValue)
            {
                client.Timeout = requestTimeout.Value;
            }
        }
    }

    class CacheableContentSourceFactory : Content.Perforce.ContentServer.ICacheableContentSourceFactory
    {
        private readonly LayoutContentSourceDescriptor m_Descriptor;

        public CacheableContentSourceFactory(LayoutContentSourceDescriptor descriptor)
        {
            m_Descriptor = descriptor;
        }

        public string GetSourceIdentification()
        {
            return $"{m_Descriptor.Name ?? string.Empty} (workspace sub-tree)";
        }

        public string GetSourceDetails()
        {
            return $"Workspace sub-tree: {m_Descriptor.WorkspaceName}";
        }

        public CacheKey GetLeaseKey(ContentSourceDescriptorBase baseDesc)
        {
            if (baseDesc is not LayoutContentSourceDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            PseudoKeyTmp1 baseKey = new()
            {
                Server = descriptor.Server,
                User = descriptor.User,
                WorkspaceName = descriptor.WorkspaceName
            };

            return UnbufferedDiskContentCache2.CreateCacheKey(baseKey);
        }

        public IContentSource? GetSourceFromLease(IContentApi api, ITmpCsRequestContext context, CacheContentLease lease)
        {
            return Fragmented.Source.FromStore(context, lease);
        }

        public IContentSource? CreateSource(IContentApi api, ITmpCsRequestContext context, ContentSourceDescriptorBase baseDesc, CacheContentLease? lease, ILogger logger, CancellationToken cancellationToken)
        {
            if (baseDesc is not LayoutContentSourceDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            var monoSource = Builder.ConstructSource(api, context.ObjectNameProvider, descriptor.Server, descriptor.User, descriptor.Tickets, descriptor.TrustFile, descriptor.WorkspaceName, cancellationToken, logger, proxyUrl: descriptor.ProxyUrl, requestTimeout: descriptor.ProxyInteropTimeoutInMs.HasValue ? TimeSpan.FromMilliseconds(descriptor.ProxyInteropTimeoutInMs.Value) : null);

            if (cancellationToken.IsCancellationRequested)
            {
                logger.LogInformation("Aborted construction of `{Source}` source (cancelled) (monolithic)", GetSourceIdentification());

                return null;
            }
            else if (monoSource == null)
            {
                logger.LogError("Failed to construct monolithic source");

                return null;
            }

            if (lease == null)
            {
                return monoSource;
            }

            (Fragmented.SourceDescriptor desc, List<Content.Perforce.Api.Managed.Sources.Content.Fragmented.FragmentDescriptor>? nodes) = monoSource.ToDescriptor2();

            ObjectSerializer.SerializeToJson(desc, Path.Combine(lease.Root, "desc.json.gz"), new()
            {
                Compressed = true,
                IgnoreDefaultValues = true,
            });

            if (nodes != null)
            {
                foreach (var node in nodes)
                {
                    ObjectSerializer.SerializeToJson(node.Dir, Path.Combine(lease.Root, node.ID.ToString()), new()
                    {
                        Compressed = true,
                        IgnoreDefaultValues = true,
                        Converters = [new WW.VV.Content.Perforce.Api.Managed.Sources.Content.FileNodeDescriptorJsonConverter()]
                    });
                }
            }

            return GetSourceFromLease(api, context, lease);
        }
    }
}
