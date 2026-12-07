using System.Text.Json.Serialization;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist
{
    public struct RuntimeFileNodeDescriptor
    {
        [JsonPropertyName("p")]
        public string Path { get; set; }
        [JsonPropertyName("v")]
        public string Version { get; set; }
        [JsonPropertyName("n")]
        public string Name { get; set; }

        internal int ComputeSize()
        {
            // Inaccurate
            return Name.Length * 2 + Path.Length * 2 + Version.Length * 2;
        }
    }
}
