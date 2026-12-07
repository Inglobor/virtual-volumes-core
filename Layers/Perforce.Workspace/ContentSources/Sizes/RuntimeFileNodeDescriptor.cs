using System.Text.Json.Serialization;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes
{
    public struct RuntimeFileNodeDescriptor
    {
        [JsonPropertyName("l")]
        public ulong Length { get; set; }
        [JsonPropertyName("r")]
        public ulong FileRevision { get; set; }
        [JsonPropertyName("n")]
        public string Name { get; set; }

        internal int ComputeSize()
        {
            return 16 + 8 + Name.Length * 2;
        }
    }

}
