namespace WW.VV.Content.Perforce.ContentServer.Standard
{
    class StandardContentServerRequestContextFactory : IContentServerRequestContextFactory
    {
        public IContentServerRequestContext Create()
        {
            return new StandardContentServerRequestContext();
        }
    }
}
