namespace WW.VV.Content.Perforce.ContentServer.Debug
{
    class DebugContentServerRequestContextFactory : IContentServerRequestContextFactory
    {
        public IContentServerRequestContext Create()
        {
            return new DebugContentServerRequestContext();
        }
    }
}