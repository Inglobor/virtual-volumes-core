using System.Text.Json.Serialization;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented
{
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
