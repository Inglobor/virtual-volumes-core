using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Text.Json;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Common
{
    public class StreamSizesAtChangeListCsDescriptor : ContentSourceDescriptorBase
    {
        public string Server { get; set; }
        public string User { get; set; }
        public string StreamPath { get; set; }
        public ulong Revision { get; set; }
        public string? Tickets { get; set; }
        public string? TrustFile { get; set; }

        // TODO: More props (line endings etc.)
        public StreamSizesAtChangeListCsDescriptor()
        {
        }

        //public override void Register(object context0, UnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent, ILogger? logger)
        //{
        //    VolumeContext context = context0 as VolumeContext;

        //    if (p4ImageCache != null)
        //    {
        //        PseudoKeyTmp1 baseKey = new()
        //        {
        //            Server = Server,
        //            User = User,
        //            DepotPath = StreamPath,
        //            Revision = Revision,
        //            Tag = "StreamSizes"
        //        };
        //        CacheKey key = p4ImageCache.CreateCacheKey(baseKey);
        //        CacheContentLease? lease = p4ImageCache.TryGetLease(key);

        //        Debug.Assert(RequireCachedContent == false || lease != null);

        //        if (lease != null)
        //        {
        //            context.RegisterAsyncSource((api, context) => WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Source.FromStore(context, lease.Root));
        //        }
        //        else
        //        {
        //            context.RegisterAsyncSource(((api, context) =>
        //            {
        //                IContentSource? source = WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Builder.ConstructStreamSource(api, context.ObjectNameProvider, Server, User, StreamPath, Revision);

        //                if (source == null)
        //                {
        //                    logger?.LogError("Could not construct `{Source}` source", "SizesAtChangelist");

        //                    return source;
        //                }

        //                (Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented.SourceDescriptor desc, List<Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented.FragmentDescriptor>? nodes) = (source as Content.Perforce.ContentServer.Sources.SizesAtChangelist.Monolithic.Source).ToDescriptor2();

        //                var lease = p4ImageCache.CreateLease(key);

        //                {
        //                    string descPath = Path.Combine(lease.Root, "desc.json");
        //                    using FileStream output = new FileStream(descPath, FileMode.Create, FileAccess.Write, FileShare.Read);

        //                    JsonSerializerOptions options = new JsonSerializerOptions()
        //                    {
        //                        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
        //                    };

        //                    options.Converters.Add(new WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.RuntimeFileNodeDescriptorJsonConverter());

        //                    JsonSerializer.Serialize<Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented.SourceDescriptor>(output, desc, options);
        //                }

        //                if (nodes != null)
        //                {
        //                    foreach (var node in nodes)
        //                    {
        //                        string descPath = Path.Combine(lease.Root, node.ID.ToString());
        //                        using FileStream output = new FileStream(descPath, FileMode.Create, FileAccess.Write, FileShare.Read);

        //                        JsonSerializer.Serialize(output, node.Dir, new JsonSerializerOptions()
        //                        {
        //                            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
        //                        });
        //                    }
        //                }

        //                p4ImageCache.CommitLease(lease);

        //                return source;
        //            }));
        //        }
        //    }
        //    else
        //    {
        //        context.RegisterAsyncSource((api, context) => WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Builder.ConstructStreamSource(api, context.ObjectNameProvider, Server, User, StreamPath, Revision));
        //    }
        //}
    }

}
