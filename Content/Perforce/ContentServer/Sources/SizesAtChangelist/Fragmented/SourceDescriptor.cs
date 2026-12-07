namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented
{
#warning I should drop most members here, this is about size only!
    public class SourceDescriptor
    {
        public string ServerUrl { get; set; }
        public ulong Changelist { get; set; }
        public string RootPath { get; set; }

        public uint? ContentId { get; set; }
    }

}
