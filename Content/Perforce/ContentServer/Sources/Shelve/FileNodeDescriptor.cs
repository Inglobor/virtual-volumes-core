using System.Text.Json.Serialization;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Shelve
{
    public struct FileNodeDescriptor
    {
        [JsonPropertyName("l")]
        public ulong? Length { get; set; }
        [JsonPropertyName("r")]
        public ulong FileRevision { get; set; }
        [JsonPropertyName("c")]
        public ulong Changelist { get; set; }
        [JsonPropertyName("n")]
        public string Name { get; set; }

        [JsonPropertyName("t")]
        public long ChangelistTimeTicks { get; set; }
        public string Digest { get; set; }

        // TODO: Is the attribute needed?
        [JsonPropertyName("e")]
        public FileTypeFlags TypeFlags { get; set; }

        [JsonPropertyName("p")]
        public string DepotPathPrefix { get; set; }

        internal int ComputeSize()
        {
            return 44 + 8 + Name.Length * 2 + 32 /* Digest - hack, uncertain value */;
        }
    }
}
