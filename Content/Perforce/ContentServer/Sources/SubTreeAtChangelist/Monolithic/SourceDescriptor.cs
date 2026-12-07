using WW.VV.Content.Perforce.Api.Managed.Sources.Content.Monolithic;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Monolithic
{
    public class SourceDescriptor
    {
        public string ServerUrl { get; set; }
        public ulong Changelist { get; set; }
        public string RootPath { get; set; }

        public DirectoryNodeDescriptor? Content { get; set; }
    }
}
