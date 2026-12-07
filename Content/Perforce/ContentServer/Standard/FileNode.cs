namespace WW.VV.Content.Perforce.ContentServer.Standard
{
    public class FileNode : NodeBase
    {
        public List<DirectoryVersionRecord> Versions { get; set; } = new List<DirectoryVersionRecord>();
    }
}
