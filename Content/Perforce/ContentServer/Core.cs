namespace WW.VV.Content.Perforce.ContentServer
{
    /// <summary>
    /// Root entity of the content server. Provides persistent presence of the content.
    /// </summary>
    public class Core
    {
        private ILowLevelContentServer m_ServerImplementation;
        private DirectoryCache m_MetadataCache;

        public Core(ILowLevelContentServer? contentServer = null)
        {
            m_ServerImplementation = contentServer ?? throw new InvalidOperationException("No content server provided");
        }

        public ILowLevelContentServer GetContentServer()
        {
            return m_ServerImplementation;
        }

        // TODO Disposable, likely
    }
}