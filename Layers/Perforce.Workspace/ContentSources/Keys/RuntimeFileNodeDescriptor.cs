using System.Text.Json.Serialization;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Keys
{
    public struct RuntimeFileNodeDescriptor
    {
        [JsonPropertyName("p")]
        public string Path { get; set; }
        
        [JsonPropertyName("r")]
        public ulong Revision { get; set; }

        [JsonPropertyName("v")]
        public string Version { get; set; }
        [JsonPropertyName("n")]
        public string Name { get; set; }

        internal int ComputeSize()
        {
            // Inaccurate
            return Name.Length * 2 + sizeof(ulong) + Path.Length * 2 + Version.Length * 2;
        }
    }
}
