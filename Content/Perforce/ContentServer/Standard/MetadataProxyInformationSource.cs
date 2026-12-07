using WW.VV.Content.Perforce.Api.Managed;
using System.Net.Http.Json;
using WW.VV.Content.Perforce.Common;


namespace WW.VV.Content.Perforce.ContentServer.Standard
{
    class MetadataProxyInformationSource: IRemoteContentSource
    {
        /// <summary>
        /// Full server + port address of the server the content source represents. This includes potential protocol and other relevant parts (e.g. `ssl:myperforce:1666`.
        /// </summary>
        public string ServerAndPort => m_ServerUrl;

        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.ContentKeys;

        private readonly string m_ServerUrl;

        private readonly Uri m_ProxyUrl;

        private readonly object m_Lock = new();
        private bool m_IsPaused = false;
        private readonly TimeSpan m_RetryTimeSpan = TimeSpan.FromMinutes(1);
        private DateTime m_RetryTime = DateTime.MinValue;

        private readonly HttpClient m_HttpClient = new();

        public MetadataProxyInformationSource(string serverUrl, Uri proxyUrl)
        {
            m_ServerUrl = serverUrl;
            m_ProxyUrl = proxyUrl;
        }

        public bool EnumerateDirectory(DepotObjectHandle typedHandle, string? explicitPath, out IP4FileSystemObjectInfo[] objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs, out int actualChangelist)
        {
            objectInfos = [];
            files = null;
            dirs = null;
            actualChangelist = 0;

            return false;
        }
        public bool EnumerateDirectory(WorkspaceDirectoryHandle typedHandle, out IP4FileSystemObjectInfo[] objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs)
        {
            objectInfos = [];
            files = null;
            dirs = null;

            return false;
        }

        public ContentKey? GetKey(string depotPath, uint revision, uint changelist)
        {
            lock (m_Lock)
            {
                if (m_IsPaused)
                {
                    if (m_RetryTime > DateTime.UtcNow)
                    {
                        return null;
                    }
                    else
                    {
                        m_IsPaused = false;
                    }
                }
            }

            // TODO: I probably want this to be file revision based, not changelist-based, as revision-based info likely is more cacheable/smaller
            KeyRequest request = new() { DepotPath = depotPath, Revision = changelist };
            KeyResponse? res = null;

            try
            {
                string url = m_ProxyUrl.ToString().TrimEnd('/') + "/api/v1/key";
                HttpResponseMessage response = m_HttpClient.PostAsJsonAsync(url, request).Result;

                res = response.Content.ReadFromJsonAsync<KeyResponse>().Result;

                if ((res == null) || (res.LbrRevision == null) || (res.LbrPath == null))
                {
                    // TODO: Log issue

                    return null;
                }
            }
            catch (Exception)
            {
                lock (m_Lock)
                {
                    if (m_IsPaused == false)
                    {
                        m_IsPaused = true;
                        m_RetryTime = DateTime.UtcNow.Add(m_RetryTimeSpan);
                    }
                }

                // TODO: Log issue

                return null;
            }

            return new() { Path = res.LbrPath, Rev = res.LbrRevision };
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                m_HttpClient.Dispose();
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
