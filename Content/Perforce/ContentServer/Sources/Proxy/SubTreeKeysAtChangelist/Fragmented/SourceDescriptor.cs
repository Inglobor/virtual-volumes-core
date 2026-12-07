namespace WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented
{
    public class SourceDescriptor
    {
        public string ServerUrl { get; set; }
        public ulong Changelist { get; set; }
        public string RootPath { get; set; }

        public uint? ContentId { get; set; }
        //public string Tag { get; set; } = "SubTreeKeysAtChangelist";
        public string Tag => "SubTreeKeysAtChangelist";
    }
}
