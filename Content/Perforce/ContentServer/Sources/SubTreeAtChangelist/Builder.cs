using Microsoft.Extensions.Logging;

using Perforce.P4;

using System;
using System.Text.Json;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Common.Serialization;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Monolithic;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist
{
    /// <summary>
    /// Constructs instance of a source.
    /// </summary>
    public class Builder
    {
        public static Monolithic.Source? ConstructSource(IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string? tickets, string? trustFile, string path, ulong changelist, CancellationToken cancellationToken)
        {
            // TODO: Canonicalize
            string rootPath = path;

            // TODO Revision type!
            bool result = api.GetTreeContent(serverUrl, userName, tickets, trustFile, rootPath, (int)changelist, out IDepotDirectoryNode4? node, cancellationToken);

            if (node == null || cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode resNode;

            resNode = SourceDirectoryNodeStub.TryConstruct3_Root(nameBuilder, node) ?? new WW.VV.Content.Perforce.Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode(nameBuilder, string.Empty, new Dictionary<string, RuntimeNodeBase>());

            // TODO: Using "string.Empty" here as the `GetTreeContent` above yields full hierarchy!!
            return new Monolithic.Source(serverUrl, changelist, string.Empty, resNode);
        }
        public static Monolithic.Source? ConstructStreamSource(IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string? tickets, string? trustFile, string path, ulong changelist, CancellationToken cancellationToken)
        {
            // TODO: Canonicalize
            string rootPath = path;

            // #error TODO: I need to revise this, make sure _imported_ stream content works (mapped paths) and that depot paths are honored - not the case here now, depot paths on files are incomplete

            // TODO Revision type!
            bool result = api.GetStreamContent(serverUrl, userName, tickets, trustFile, rootPath, (int)changelist, out IDepotDirectoryNode4? node, cancellationToken);

            if (node == null || cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode resNode;

            resNode = SourceDirectoryNodeStub.TryConstruct3_Root(nameBuilder, node) ?? new WW.VV.Content.Perforce.Api.Managed.Sources.Content.Monolithic.RuntimeDirectoryNode(nameBuilder, string.Empty, new Dictionary<string, RuntimeNodeBase>());

            return new Monolithic.Source(serverUrl, changelist, rootPath, resNode);
        }
    }

    class CacheableContentSourceFactory1_SubTree : ICacheableContentSourceFactory
    {
        private readonly SubTreeAtChangeListCsDescriptor m_Descriptor;

        public CacheableContentSourceFactory1_SubTree(SubTreeAtChangeListCsDescriptor descriptor)
        {
            m_Descriptor = descriptor;
        }

        public string GetSourceIdentification()
        {
            return $"{m_Descriptor.Name ?? string.Empty} (depot sub-tree at changelist)";
        }

        public string GetSourceDetails()
        {
            return $"Depot sub-tree at changelist: {m_Descriptor.DepotPath} at {m_Descriptor.Revision}";
        }

        public CacheKey GetLeaseKey(ContentSourceDescriptorBase baseDesc)
        {
            if (baseDesc is not SubTreeAtChangeListCsDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            PseudoKeyTmp1 baseKey = new()
            {
                Server = descriptor.Server,
                User = descriptor.User,
                DepotPath = descriptor.DepotPath,
                Revision = descriptor.Revision
            };

            return UnbufferedDiskContentCache2.CreateCacheKey(baseKey);
        }

        public IContentSource? GetSourceFromLease(IContentApi api, ITmpCsRequestContext context, CacheContentLease lease)
        {
            return Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Fragmented.Source.FromStore(context, lease);
        }

        public IContentSource? CreateSource(IContentApi api, ITmpCsRequestContext context, ContentSourceDescriptorBase baseDesc, CacheContentLease? lease, ILogger logger, CancellationToken cancellationToken)
        {
            if (baseDesc is not SubTreeAtChangeListCsDescriptor descriptor)
            {
                throw new InvalidCastException();
            }

            var monoSource = WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Builder.ConstructSource(api, context.ObjectNameProvider, descriptor.Server, descriptor.User, descriptor.Tickets, descriptor.TrustFile, descriptor.DepotPath, descriptor.Revision, cancellationToken);

            if (monoSource == null)
            {
                return null;
            }

            if (lease == null)
            {
                return monoSource;
            }

            (Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Fragmented.SourceDescriptor desc, List<FragmentDescriptor>? nodes) = monoSource.ToDescriptor2();

            {
                ObjectSerializer.SerializeToJson(desc, Path.Combine(lease.Root, "desc.json.gz"), Fragmented.SourceDescriptor.GetSerializerOptions());

                if (nodes != null)
                {
                    foreach (var node in nodes)
                    {
                        string descPath = Path.Combine(lease.Root, node.ID.ToString());

                        ObjectSerializer.SerializeToJson(node.Dir, descPath, DirectoryNodeDescriptor.GetSerializerOptions());
                    }
                }
            }

            try
            {
                return GetSourceFromLease(api, context, lease);
            }
            catch (Exception error)
            {
                logger.LogError("Failed to deserialize freshly created store from lease {Path}: {Error}", lease.Root, error.Message);

                throw;
            }
        }
    }
}
