using System.Text.Json.Serialization;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented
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
            uint size = 0;

            if (Dirs != null)
            {
                foreach (var dir in Dirs)
                {
                    size += dir.ComputeSize();
                }
            }

            if (VDirs != null)
            {
                foreach (var dir in VDirs)
                {
                    size += (uint) dir.ComputeSize();
                }
            }

            if (Files != null)
            {
                foreach (var file in Files)
                {
                    size += (uint) file.ComputeSize();
                }
            }

            return (uint)(32 + Name.Length * 2 + size);
        }
    }
}
