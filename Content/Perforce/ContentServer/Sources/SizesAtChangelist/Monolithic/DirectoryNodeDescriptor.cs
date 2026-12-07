using System.Text.Json.Serialization;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Monolithic
{
    public class DirectoryNodeDescriptor
    {
        [JsonPropertyName("n")]
        public string Name { get; set; }
        [JsonPropertyName("d")]
        public DirectoryNodeDescriptor[]? Dirs { get; set; }
        [JsonPropertyName("f")]
        public RuntimeFileNodeDescriptor[]? Files { get; set; }
    }
}
