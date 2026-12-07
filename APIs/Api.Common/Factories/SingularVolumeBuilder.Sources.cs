using Microsoft.Extensions.Logging;

using System.IO;
using System.Runtime.Intrinsics.X86;

using WW.VV.Adapters.Common;
using WW.VV.Api.Configuration;
using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core.APIs;

namespace WW.VV.Api.Factories
{
    /// <summary>
    /// Configurables pertaining to volume content sources (P4 etc.).
    /// </summary>
    public partial class SingularVolumeBuilder
    {
        protected ContentSourceBuilder m_ContentSourceBuilder = new();

        public IVolumeBuilder UseContentSource(ContentSourceDescriptorBase contentSource)
        {
            m_ContentSourceBuilder.UseContentSource(contentSource);

            return this;
        }

        public IVolumeBuilder UseSubTreeAtChangeListContentSource(string serverUrl, string userName, string path, ulong changelist)
        {
            m_ContentSourceBuilder.UseSubTreeAtChangeListContentSource(serverUrl, userName, path, changelist);

            return this;
        }

        public IVolumeBuilder UseStreamSizesAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist)
        {
            m_ContentSourceBuilder.UseStreamSizesAtChangeListContentSource(serverUrl, userName, streamPath, changelist);

            return this;
        }

        public IVolumeBuilder UseStreamAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist)
        {
            m_ContentSourceBuilder.UseStreamAtChangeListContentSource(serverUrl, userName, streamPath, changelist);

            return this;
        }

        public IVolumeBuilder UseSubTreeKeysAtChangeListContentSource(string serverUrl, string userName, string depotPath, ulong changelist, string proxyUrl)
        {
            m_ContentSourceBuilder.UseSubTreeKeysAtChangeListContentSource(serverUrl, userName, depotPath, changelist, proxyUrl);

            return this;
        }

        public IVolumeBuilder UseStreamKeysAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist, string proxyUrl)
        {
            m_ContentSourceBuilder.UseStreamKeysAtChangeListContentSource(serverUrl, userName, streamPath, changelist, proxyUrl);

            return this;
        }

        protected List<IRemoteContentSource> m_RemoteContentSources = new();
        protected List<IContentSource> m_ContentSources = new();

        public IVolumeBuilder WithServerInformationSource(string server, string user)
        {
            m_ContentSourceBuilder.Configuration.RemoteSources.Add(new Content.Perforce.Common.ServerInformationSourceDescriptor() { Server = server, User = user });

            return this;
        }
        public IVolumeBuilder WitMetaDataProxyInformationSource(string server, Uri proxyUrl)
        {
            m_ContentSourceBuilder.Configuration.RemoteSources.Add(new Content.Perforce.Common.MetaDataProxyInformationSourceDescriptor() { Server = server, ProxyUri = proxyUrl });

            return this;
        }

        public IVolumeBuilder WithDevContentSource(IContentSource source)
        {
            m_ContentSources.Add(source);

            return this;
        }
        public IVolumeBuilder WithDevContentSource(IRemoteContentSource source)
        {
            m_RemoteContentSources.Add(source);

            return this;
        }

        public IVolumeBuilder UseAllowDeserialize(bool use = true)
        {
            m_ContentSourceBuilder.Configuration.AllowDeserialize = use;

            return this;
        }
        public IVolumeBuilder UseRequireCachedContent(bool use = true)
        {
            m_ContentSourceBuilder.Configuration.RequireCachedContent = use;

            return this;
        }

        public IVolumeBuilder UseContentRoot(string path)
        {
            m_ContentSourceBuilder.Configuration.ContentRoot = path;

            return this;
        }
    }
}
