namespace WW.VV.Content.Perforce.ContentServer.Shelve
{
    //class FragmentedHandleGetResult
    //{
    //    public SafeFileHandle? ContentH { get; internal set; }
    //    public SafeFileHandle? IndexH { get; internal set; }
    //    public Standard.ContentMode Mode { get; internal set; }
    //}

    class ContextFactory : IContentServerRequestContextFactory
    {
        public IContentServerRequestContext Create()
        {
            return new StandardContentServerRequestContext();
        }
    }
}
