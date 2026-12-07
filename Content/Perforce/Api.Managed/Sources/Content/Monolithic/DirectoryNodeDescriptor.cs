using System.Text.Json.Serialization;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content.Monolithic
{
    public class DirectoryNodeDescriptor
    {
        [JsonPropertyName("n")]
        public string Name { get; set; }
        [JsonPropertyName("d")]
        public DirectoryNodeDescriptor[]? Dirs { get; set; }
        [JsonPropertyName("f")]
        public FileNodeDescriptor[]? Files { get; set; }
    }
}
