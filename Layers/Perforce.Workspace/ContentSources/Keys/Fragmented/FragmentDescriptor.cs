namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Fragmented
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
