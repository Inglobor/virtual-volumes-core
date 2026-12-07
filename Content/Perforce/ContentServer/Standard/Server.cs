using Microsoft.Extensions.Logging;
using System.Text.Json;
using WW.VV.Content.Perforce.ContentServer.Standard.Model.Storage.V1;
using WW.VV.Common.Paths;


namespace WW.VV.Content.Perforce.ContentServer.Standard
{
    public class Server : ServerBase
    {
        /// <summary>
        /// Stores version history of directory nodes.
        /// </summary>
        private ContentNode m_DirectoryVersionRoot = new();

        public Server(string syncStoreRoot, ILogger logger, IObjectNameProvider objectNameBuilder, Api.Managed.ServerApi serverApi, Settings? settings = null) :
            base(syncStoreRoot, logger, objectNameBuilder, settings, serverApi)
        {
        }

        private const int CurrentVersion = 1;

        public override void Serialize()
        {
            string localPath = Path.Combine(m_SyncStoreRoot, "meta", CurrentVersion.ToString(), "store.mono.json");
            var descriptor = m_DirectoryVersionRoot.ToStorageDescriptor();

            Directory.CreateDirectory(Path.GetDirectoryName(localPath));

            using FileStream output = new FileStream(localPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);

            JsonSerializer.Serialize<ContentNodeStorageDescriptor>(output, descriptor, new JsonSerializerOptions() { WriteIndented = true });
        }
        
        public override void TryDeserialize()
        {
            string localPath = Path.Combine(m_SyncStoreRoot, "meta", CurrentVersion.ToString(), "store.mono.json");

            if (File.Exists(localPath) == false)
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(localPath));

            using FileStream input = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            ContentNodeStorageDescriptor descriptor = JsonSerializer.Deserialize<ContentNodeStorageDescriptor>(input);

            m_DirectoryVersionRoot = ContentNode.FromDescriptor(descriptor);
        }

        protected internal override FileAccessContextBase GetFullContext(ServerBase server, string localPath, DepotObjectHandle typedHandle, ILogger logger)
        {
            return new FullFileAccessContext(this, localPath, typedHandle, m_Logger);
        }

        protected internal override FileAccessContextBase GetFragmentedContext(ServerBase server, string localPath, DepotObjectHandle typedHandle, ILogger logger, ulong fileSizeEstimate)
        {
            return new FragmentableFileAccessContext(this, localPath, typedHandle, m_Logger, fileSizeEstimate);
        }
    }
}
