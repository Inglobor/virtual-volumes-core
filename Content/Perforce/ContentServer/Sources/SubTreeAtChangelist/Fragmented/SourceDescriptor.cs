using WW.VV.Common.Serialization;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Fragmented
{
    public class SourceDescriptor
    {
        public string ServerUrl { get; set; }
        public ulong Changelist { get; set; }
        public string RootPath { get; set; }

        public uint? ContentId { get; set; }

        public static SerializerOptions GetSerializerOptions()
        {
            return new()
                {
                    Compressed = true,
                    Converters = [new Api.Managed.Sources.Content.FileNodeDescriptorJsonConverter()],
                    IgnoreDefaultValues = true
                };
        }
    }
}
