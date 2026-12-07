using System.Text.Json.Serialization;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content
{
    public struct FileNodeDescriptor
    {
        [JsonPropertyName("l")]
        public ulong Length { get; set; }

#warning TODO: This should be get-only eventually ~ once I get rid of old sources
        [JsonPropertyName("x")]
        public bool IsTextual
        {
            readonly get => TypeFlags.IsTextual();
            set
            {
                if (TypeFlags == FileTypeFlags.Undefined)
                {
                    TypeFlags = value ? FileTypeFlags.Text : FileTypeFlags.Binary;
                }
            }
        }

#warning WIP: check the "json prop" is unnecessary
        // [JsonPropertyName("e")]
        public FileTypeFlags TypeFlags { get; set; }

        [JsonPropertyName("r")]
        public ulong FileRevision { get; set; }
        [JsonPropertyName("c")]
        public ulong Changelist { get; set; }
        [JsonPropertyName("n")]
        public string Name { get; set; }

        [JsonPropertyName("t")]
        public long ChangelistTimeInSeconds { get; set; }
        [JsonPropertyName("w")]
        public long LastWriteTimeInSeconds { get; set; }

        /// <summary>
        /// Parental part of file's actual depot path.
        /// </summary>
        [JsonPropertyName("f")]
        public string ParentDepotPath { get; set; }

        internal int ComputeSize()
        {
            // Inaccurate
            return 56 + 8 + Name.Length * 2 + (ParentDepotPath?.Length ?? 0) * 2;
        }
    }
}
