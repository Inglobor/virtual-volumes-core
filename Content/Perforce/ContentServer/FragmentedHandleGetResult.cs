using Microsoft.Win32.SafeHandles;


namespace WW.VV.Content.Perforce.ContentServer
{
    public class FragmentedHandleGetResult
    {
        public SafeFileHandle? ContentH { get; internal set; }
        public SafeFileHandle? IndexH { get; internal set; }
        public ContentMode Mode { get; internal set; }
    }
}
