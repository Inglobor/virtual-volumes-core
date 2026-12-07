using System.Text.Json.Serialization;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented
{
    /// <summary>
    /// Describes child directory node which is a root of a fragment.
    /// </summary>
    public class FragmentNodeDescriptor
    {
        [JsonPropertyName("n")]
        public string Name { get; set; }
        [JsonPropertyName("i")]
        public uint Id { get; set; }

        internal int ComputeSize()
        {
            return 16 + 8 + Name.Length * 2;
        }
    }
}
