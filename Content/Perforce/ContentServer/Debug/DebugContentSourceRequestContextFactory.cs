namespace WW.VV.Content.Perforce.ContentServer.Debug
{
    class DebugContentSourceRequestContextFactory : IContentServerRequestContextFactory
    {
        public IContentServerRequestContext Create()
        {
            return new DebugContentSourceRequestContext();
        }
    }

}