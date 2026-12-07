using System.Diagnostics;
using System.Text.Json.Serialization;

using WW.VV.Common.Serialization;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented
{
    public struct DirectoryNodeDescriptor
    {
        [JsonPropertyName("n")]
        public string Name { get; set; }
        [JsonPropertyName("d")]
        public DirectoryNodeDescriptor[]? Dirs { get; set; }
        public FragmentNodeDescriptor[]? VDirs { get; set; }
        [JsonPropertyName("f")]
        public FileNodeDescriptor[]? Files { get; set; }

        internal uint ComputeSize()
        {
            uint totalSize = (uint)(32 + Name.Length * 2);

            if (Dirs != null)
            {
                foreach (var dir in Dirs)
                {
                    totalSize += dir.ComputeSize();
                }
            }

            if (VDirs != null)
            {
                foreach (var dir in VDirs)
                {
                    totalSize += (uint)dir.ComputeSize();
                }
            }

            if (Files != null)
            {
                foreach (var file in Files)
                {
                    totalSize += (uint)file.ComputeSize();
                }
            }

            return totalSize;
        }

        public static SerializerOptions GetSerializerOptions()
        {
            return new()
            {
                IgnoreDefaultValues = true,
                Converters = new JsonConverter[] { new Api.Managed.Sources.Content.FileNodeDescriptorJsonConverter(), new Api.Managed.Sources.Content.Fragmented.DirectoryNodeDescriptorJsonConverter() },
                Compressed = true
            };
        }
    }
}
