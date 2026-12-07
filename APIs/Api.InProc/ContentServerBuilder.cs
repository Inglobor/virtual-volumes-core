using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Api.Factories;
using WW.VV.Common.Cache2;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist;
using WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented;
using WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Fragmented;
using WW.VV.Content.Perforce.ContentServer.Standard;
using WW.VV.Core;

namespace WW.VV.Api.InProc
{
    public class ContentServerBuilder
    {
        bool allowDeserialize;
        IUnbufferedDiskContentCache2? p4ImageCache;
        public bool RequireCachedContent { get; set; }

        public ContentServerBuilder UseAllowNodeQueries(bool use = true)
        {
            return this;
        }
        public ContentServerBuilder UseAllowDeserialize(bool use = true)
        {
            allowDeserialize = use;

            return this;
        }
        public ContentServerBuilder UseP4ImageCache(IUnbufferedDiskContentCache2? instance)
        {
            p4ImageCache = instance;

            return this;
        }
        public ContentServerBuilder UseRequireCachedContent(bool use = true)
        {
            RequireCachedContent = use;

            return this;
        }

        private ILogger? m_Logger;

        public ContentServerBuilder UseLogger(ILogger logger)
        {
            m_Logger = logger;

            return this;
        }

        public string? ContentRoot { get; private set; }

        public ContentServerBuilder UseContentRoot(string path)
        {
            ContentRoot = path;

            return this;
        }

        private ContentSourceBuilder m_ContentSourceBuilder = new();

        //[Obsolete("Use volume builder instead")]
        //public ContentServerBuilder UseSubTreeAtChangeListContentSource(string serverUrl, string userName, string path, ulong changelist)
        //{
        //    m_ContentSourceBuilder.UseSubTreeAtChangeListContentSource(serverUrl, userName, path, changelist);

        //    return this;
        //}

        //[Obsolete("Use volume builder instead")]
        //public ContentServerBuilder UseStreamSizesAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist)
        //{
        //    m_ContentSourceBuilder.UseStreamSizesAtChangeListContentSource(serverUrl, userName, streamPath, changelist);

        //    return this;
        //}

        //[Obsolete("Use volume builder instead")]
        //public ContentServerBuilder UseStreamAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist)
        //{
        //    m_ContentSourceBuilder.UseStreamAtChangeListContentSource(serverUrl, userName, streamPath, changelist);

        //    return this;
        //}

        //[Obsolete("Use volume builder instead")]
        //public ContentServerBuilder UseSubTreeKeysAtChangeListContentSource(string serverUrl, string userName, string depotPath, ulong changelist, string proxyUrl)
        //{
        //    m_ContentSourceBuilder.UseSubTreeKeysAtChangeListContentSource(serverUrl, userName, depotPath, changelist, proxyUrl);

        //    return this;
        //}

        //[Obsolete("Use volume builder instead")]
        //public ContentServerBuilder UseStreamKeysAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist, string proxyUrl)
        //{
        //    m_ContentSourceBuilder.UseStreamKeysAtChangeListContentSource(serverUrl, userName, streamPath, changelist, proxyUrl);

        //    return this;
        //}

        public IObjectNameProvider? ObjectNameProvider { get; private set; }

        public ContentServerBuilder WithObjectNameProvider(IObjectNameProvider instance)
        {
            ObjectNameProvider = instance;

            return this;
        }

        public ILowLevelContentServer Build()
        {
            if (ContentRoot == null)
            {
                throw new InvalidOperationException($"{nameof(ContentRoot)} not defined");
            }
            
            ObjectNameProvider ??= ObjectNameProviderFactory.GetObjectNameProvider();

            Server contentServer = new(ContentRoot, m_Logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, ObjectNameProvider, new(m_Logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance), new Settings()); // This one is hopefully/probably test-only/obsolete

            // DirectoryCache directoryCache = new(ContentRoot, m_Logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

            //#error TODO: This needs to be moved
            //ServerVolumeContext context = new(ContentRoot, m_Logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, ObjectNameProvider, new Settings(), server: contentServer);

            //m_ContentSourceBuilder.Build(context, p4ImageCache, RequireCachedContent);

            if (allowDeserialize)
            {
                contentServer.TryDeserialize();
            }

            return contentServer;
        }
    }
}
