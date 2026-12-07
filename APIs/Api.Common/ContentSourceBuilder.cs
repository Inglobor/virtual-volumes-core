using Microsoft.Extensions.Logging;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Api
{
    public class ContentSourceBuilder
    {
        private readonly Common.Configuration.CsVolumeContextConfiguration m_ContentSources = new();

        public ContentSourceBuilder()
        {
        }

        public ContentSourceBuilder(CsVolumeContextConfiguration configuration)
        {
            m_ContentSources = configuration;
        }

        public Common.Configuration.CsVolumeContextConfiguration Configuration => m_ContentSources;
        
        internal void UseContentSource(ContentSourceDescriptorBase contentSource)
        {
            m_ContentSources.ContentSources.Add(contentSource);
        }

        internal void UseSubTreeAtChangeListContentSource(string serverUrl, string userName, string path, ulong changelist, string? tickets = null)
        {
            m_ContentSources.ContentSources.Add(new SubTreeAtChangeListCsDescriptor() { Serializable = true, Server = serverUrl, User = userName, Tickets = tickets, DepotPath = path, Revision = changelist });
        }

        internal void UseStreamAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist, string? tickets = null)
        {
            m_ContentSources.ContentSources.Add(new StreamAtChangeListCsDescriptor() { Serializable = true, Server = serverUrl, User = userName, Tickets = tickets, StreamPath = streamPath, Revision = changelist });
        }
        // TODO: Add support for CRLF/encoding/... overrides
        internal void UseStreamSizesAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist, string? tickets = null)
        {
            m_ContentSources.ContentSources.Add(new StreamSizesAtChangeListCsDescriptor() { Serializable = true, Server = serverUrl, User = userName, Tickets = tickets, StreamPath = streamPath, Revision = changelist });
        }

        public void UseSubTreeKeysAtChangeListContentSource(string serverUrl, string userName, string depotPath, ulong changelist, string proxyUrl)
        {
            m_ContentSources.ContentSources.Add(new KeysAtChangelistCsDescriptor() { Serializable = true, Server = serverUrl, User = userName, Path = depotPath, Changelist = changelist, ProxyUrl = proxyUrl, Mode = KeyQueryMode.Path });
        }

        public void UseStreamKeysAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist, string proxyUrl)
        {
            m_ContentSources.ContentSources.Add(new KeysAtChangelistCsDescriptor()
            {
                Serializable = true,
                Server = serverUrl,
                User = userName,
                Path = streamPath,
                Changelist = changelist,
                ProxyUrl = proxyUrl,
                Mode = KeyQueryMode.Stream
            });
        }

        public bool Any => m_ContentSources.ContentSources.Any();
    }
}
