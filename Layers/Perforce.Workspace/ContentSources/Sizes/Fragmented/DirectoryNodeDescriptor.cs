using System.Text.Json.Serialization;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.Fragmented
{
    public struct DirectoryNodeDescriptor
    {
        [JsonPropertyName("n")]
        public string Name { get; set; }
        [JsonPropertyName("d")]
        public DirectoryNodeDescriptor[]? Dirs { get; set; }
        public FragmentNodeDescriptor[]? VDirs { get; set; }
        [JsonPropertyName("f")]
        public RuntimeFileNodeDescriptor[]? Files { get; set; }

        internal uint ComputeSize()
        {
            return (uint)(32 + Name.Length * 2 + Dirs?.Sum(d => d.ComputeSize()) ?? 0 + VDirs?.Sum(v => v.ComputeSize()) ?? 0 + Files?.Sum(f => f.ComputeSize()) ?? 0);
        }
    }

}
