using Microsoft.Extensions.Logging;

using System;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Text.Json;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Common.Serialization;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources;
using WW.VV.Layers.Perforce.Workspace.Configuration;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.Monolithic;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Static;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes
{
    /// <summary>
    /// Constructs instance of a source.
    /// </summary>
    public class Builder
    {
        // TODO: Add _fragmented_ support here directly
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

        private static Monolithic.Source? ConstructSourceDirectly(IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string tickets, string? trustFile, string workspaceName, CancellationToken cancellationToken)
        {
            bool result = api.GetWorkspaceSizes(serverUrl, userName, tickets, trustFile, workspaceName, null, out IDepotDirectoryNode4? node, cancellationToken);

            if (node == null || cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            SourceDirectoryNodeStub stub = new SourceDirectoryNodeStub(nameBuilder, node);

            return new Monolithic.Source(serverUrl, workspaceName, stub.ToRuntimeNode(nameBuilder) as RuntimeDirectoryNode);
        }

        public static void FromDescriptor(IVolumeContext context0, SizesContentSourceDescriptor descriptor, IUnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent, bool requireQueriedContent, ILogger? logger)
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

                using HttpRequestMessage requestMessage = new(HttpMethod.Post, proxyUrl + $"/api/v1/workspace/sizes");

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
                logger.LogError("Failed to obtain information for source `{Name}` of type `{Type}` from remote service: {Error}", "TODO", typeof(Monolithic.Source).FullName, error);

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
                logger.LogError("Failed to deserialize information for source `{Name}` of type `{Type}` as received from remote service: {Error}", "TODO", typeof(Monolithic.Source).FullName, error);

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
        private readonly SizesContentSourceDescriptor m_Descriptor;

        public CacheableContentSourceFactory(SizesContentSourceDescriptor descriptor)
        {
            m_Descriptor = descriptor;
        }

        public string GetSourceIdentification()
        {
            return $"{m_Descriptor.Name ?? string.Empty} (workspace content sizes at changelist)";
        }

        public string GetSourceDetails()
        {
            return $"Workspace content sizes at changelist: {m_Descriptor.WorkspaceName}";
        }

        public CacheKey GetLeaseKey(ContentSourceDescriptorBase baseDesc)
        {
            if (baseDesc is not SizesContentSourceDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            PseudoKeyTmp1 baseKey = new()
            {
                Server = descriptor.Server,
                User = descriptor.User,
                WorkspaceName = descriptor.WorkspaceName,
                Tag = "Sizes"
            };

            return UnbufferedDiskContentCache2.CreateCacheKey(baseKey);
        }

        public IContentSource? GetSourceFromLease(IContentApi api, ITmpCsRequestContext context, CacheContentLease lease)
        {
            return Fragmented.Source.FromStore(context, lease);
        }

        public IContentSource? CreateSource(IContentApi api, ITmpCsRequestContext context, ContentSourceDescriptorBase baseDesc, CacheContentLease? lease, ILogger logger, CancellationToken cancellationToken)
        {
            if (baseDesc is not SizesContentSourceDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            var monoSource = Builder.ConstructSource(api, context.ObjectNameProvider, descriptor.Server, descriptor.User, descriptor.Tickets, descriptor.TrustFile, descriptor.WorkspaceName, cancellationToken, logger, proxyUrl: descriptor.ProxyUrl, requestTimeout: descriptor.ProxyInteropTimeoutInMs.HasValue ? TimeSpan.FromMilliseconds(descriptor.ProxyInteropTimeoutInMs.Value) : null);

            if (monoSource == null)
            {
                return null;
            }

            if (lease == null)
            {
                return monoSource;
            }

            (Fragmented.SourceDescriptor desc, List<Fragmented.FragmentDescriptor>? nodes) = monoSource.ToDescriptor2();

            ObjectSerializer.SerializeToJson(desc, Path.Combine(lease.Root, "desc.json.gz"), new()
            {
                Compressed = true,
                IgnoreDefaultValues = true,
                Converters = [new RuntimeFileNodeDescriptorJsonConverter()]
            });

            if (nodes != null)
            {
                foreach (var node in nodes)
                {
                    ObjectSerializer.SerializeToJson(node.Dir, Path.Combine(lease.Root, node.ID.ToString()), new()
                    {
                        Compressed = true,
                        IgnoreDefaultValues = true
                    });
                }
            }

            return GetSourceFromLease(api, context, lease);
        }
    }

    /// <summary>
    /// Build-time directory node type.
    /// </summary>
    public class SourceDirectoryNodeStub
    {
        private List<object> m_Nodes;
        private IDepotDirectoryNode4 m_Content;

        public SourceDirectoryNodeStub(ICanonicObjectNameBuilder builder, IDepotDirectoryNode4 dirNode)
        {
            m_Nodes = new(dirNode.Children.Count);
            m_Content = dirNode;

            foreach (var child in dirNode.Children)
            {
                if (child is IDepotDirectoryNode4 dir)
                {
                    m_Nodes.Add(new SourceDirectoryNodeStub(builder, dir));
                }
                else if (child is IFileNodeEntry4 file)
                {
                    m_Nodes.Add(ConstructRuntimeFileNode(builder, file));
                }
            }
        }

        private static RuntimeFileNode ConstructRuntimeFileNode(ICanonicObjectNameBuilder builder, IFileNodeEntry4 file)
        {
            if (file.Change == ChangeType.Delete)
            {
                throw new InvalidOperationException("Unexpected deleted file in sizes data");
            }

            if (file.Name2.HasValue == false)
            {
                throw new InvalidOperationException("Unexpected nameless file in sizes data");
            }

            CanonicObjectName name = builder.GetCanonicName(file.Name2.Value.Span);
            RuntimeFileNode runtimeNode = new RuntimeFileNode(name, file.FileSize, file.FileRevision);

            return runtimeNode;
        }

        public RuntimeNodeBase? ToRuntimeNode(IObjectNameProvider nameBuilder)
        {
            List<RuntimeNodeBase> nodes = new(m_Nodes.Count);

            foreach (var node in m_Nodes)
            {
                if (node is RuntimeFileNode file)
                {
                    nodes.Add(file);
                }
                else if (node is SourceDirectoryNodeStub dir)
                {
                    RuntimeNodeBase? subNode = dir.ToRuntimeNode(nameBuilder);

                    if (subNode != null)
                    {
                        nodes.Add(subNode);
                    }
                }
                else
                {
                    throw new InvalidOperationException("Unexpected node type");
                }
            }

            if (nodes.Any() == false)
            {
                return null;
            }

            RuntimeDirectoryNode runtimeNode = new RuntimeDirectoryNode(nameBuilder, m_Content.NameString, nodes);

            return runtimeNode;
        }
    }
}
