namespace WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented
{
    /// <summary>
    /// Describes root of a fragment (ID and root dir).
    /// </summary>
    public class FragmentDescriptor
    {
        public uint ID { get; set; }
        public DirectoryNodeDescriptor Dir { get; set; }
    }
}
