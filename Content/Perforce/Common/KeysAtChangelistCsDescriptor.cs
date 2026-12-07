using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Text.Json;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Common
{
    public class KeysAtChangelistCsDescriptor : ContentSourceDescriptorBase
    {
        public string Server { get; set; }
        public string User { get; set; }
        public string Path { get; set; }
        public ulong Changelist { get; set; }
        public string ProxyUrl { get; set; }
        public Content.Perforce.Common.KeyQueryMode Mode { get; set; }
        public TimeSpan? RequestTimeout { get; set; }

        public KeysAtChangelistCsDescriptor()
        {
        }

        //public override void Register(object context0, UnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent, ILogger? logger)
        //{
        //    IVolumeContext context = context0 as IVolumeContext;

        //    if (p4ImageCache != null)
        //    {
        //        PseudoKeyTmp1 baseKey = new()
        //        {
        //            Server = Server,
        //            User = User,
        //            DepotPath = Path,
        //            Revision = Changelist,
        //            Tag = "SubTreeKeysAtChangelist"
        //        };

        //        CacheKey key = p4ImageCache.CreateCacheKey(baseKey);
        //        CacheContentLease? lease = p4ImageCache.TryGetLease(key);

        //        Debug.Assert(RequireCachedContent == false || lease != null);

        //        if (lease != null)
        //        {
        //            context.RegisterAsyncSource((api, context) => Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented.Source.FromStore(context, lease.Root));
        //        }
        //        else
        //        {
        //            context.RegisterAsyncSource((api, context) =>
        //            {
        //                IContentSource? source = WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Builder.ConstructSource(api, context.ObjectNameProvider, Server, User, Path, Changelist, ProxyUrl, Mode);

        //                if (source == null)
        //                {
        //                    logger?.LogError("Could not construct `{Source}` source", "SubTreeKeysAtChangelist");

        //                    return source;
        //                }

        //                (Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented.SourceDescriptor desc, List<Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented.FragmentDescriptor>? nodes) = (source as WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Monolithic.Source).ToDescriptor2();

        //                var lease = p4ImageCache.CreateLease(key);

        //                {
        //                    string descPath = System.IO.Path.Combine(lease.Root, "desc.json");
        //                    using FileStream output = new FileStream(descPath, FileMode.Create, FileAccess.Write, FileShare.Read);

        //                    JsonSerializerOptions options = new JsonSerializerOptions()
        //                    {
        //                        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
        //                    };

        //                    options.Converters.Add(new WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.RuntimeFileNodeDescriptorJsonConverter());

        //                    JsonSerializer.Serialize(output, desc, options);
        //                }

        //                if (nodes != null)
        //                {
        //                    foreach (var node in nodes)
        //                    {
        //                        string descPath = System.IO.Path.Combine(lease.Root, node.ID.ToString());
        //                        using FileStream output = new FileStream(descPath, FileMode.Create, FileAccess.Write, FileShare.Read);

        //                        JsonSerializer.Serialize(output, node.Dir, new JsonSerializerOptions()
        //                        {
        //                            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
        //                        });
        //                    }
        //                }

        //                p4ImageCache.CommitLease(lease);

        //                return source;
        //            });
        //        }
        //    }
        //    else
        //    {
        //        context.RegisterAsyncSource((api, context) => WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Builder.ConstructSource(api, context.ObjectNameProvider, Server, User, Path, Changelist, ProxyUrl, Mode));
        //    }
        //}
    }
}
