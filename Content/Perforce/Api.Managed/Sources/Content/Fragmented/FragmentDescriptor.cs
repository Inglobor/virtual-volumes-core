namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented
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
