namespace WW.VV.Content.Perforce.ContentServer.Sources.Server
{
    public class SourceDescriptor
    {
        public string ServerUrl { get; set;}
        public ulong Changelist { get; set;}
        public string RootPath { get; set;}

        // public DirectoryNodeDescriptor? Content { get; set;}
    }
}
