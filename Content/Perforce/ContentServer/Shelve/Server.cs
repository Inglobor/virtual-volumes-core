using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;


namespace WW.VV.Content.Perforce.ContentServer.Shelve
{
    /// <summary>
    /// Content server version specific for shelve content.
    /// </summary>
    public class Server : ServerBase
    {
        public Server(string syncStoreRoot, ILogger logger, IObjectNameProvider objectNameBuilder, IContentApi serverApi, Settings? settings = null):
            base(syncStoreRoot, logger, objectNameBuilder, settings, serverApi)
        {
            if (Directory.Exists(m_SyncStorePathRoot))
            {
                Directory.Delete(m_SyncStorePathRoot, true);
            }
        }

        protected override bool ShouldPerformContentMaintenance => false;

        protected internal override FileAccessContextBase GetFullContext(ServerBase server, string localPath, DepotObjectHandle typedHandle, ILogger logger)
        {
            return new FullFileAccessContext(this, localPath, typedHandle, m_Logger);
        }

        protected internal override FileAccessContextBase GetFragmentedContext(ServerBase server, string localPath, DepotObjectHandle typedHandle, ILogger logger, ulong fileSizeEstimate)
        {
            return new FragmentableFileAccessContext(this, localPath, typedHandle, m_Logger);
        }
    }
}
