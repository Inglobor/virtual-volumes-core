using Microsoft.Win32.SafeHandles;
using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Reflection.Metadata;
using System.Text.Json;
using System.Threading;

using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Common.OpSync.Generic2;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System;
using WW.VV.Common.Paths;
using WW.VV.Common.Cache2;
using Perforce.P4;
using WW.VV.Content.Perforce.ContentServer.Standard;
using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.ContentServer.Sources;

namespace WW.VV.Content.Perforce.ContentServer
{
    public partial class VolumeContext
    {
        private readonly object m_SourceLock = new();
        private readonly object m_SourceConstructionLock = new();

        /// <summary>
        /// Read-only set of sources to use when processing query.
        /// </summary>
        private List<IContentSource> m_Sources = new List<IContentSource>();
        private Dictionary<int, Task<bool>> m_SourceConstructions = new();
        private int m_NextSourceToken = 1;
        private CancellationTokenSource m_CancellationTokenSource = new();
        private ManualResetEventSlim? m_SourceConstructionSyncEvent;

        protected IEnumerable<IContentSource> Sources
        {
            // TODO: This should not be lock-based but rather volatile/interlocked?
            get
            {
                lock (m_SourceLock)
                {
                    return m_Sources;
                }
            }
        }

        protected IEnumerable<IRemoteContentSource> RemoteSources
        {
            // TODO: This should not be lock-based but rather volatile/interlocked?
            get
            {
                lock (m_SourceLock)
                {
                    return m_RemoteSources;
                }
            }
        }

        private List<IRemoteContentSource> m_RemoteSources = new();

        public void WaitForPendingSourceConstructions()
        {
            ManualResetEventSlim? waitTarget = null;

            lock (m_SourceConstructionLock)
            {
                if (m_SourceConstructions.Where(task => (task.Value.IsCompleted == false) && (task.Value.IsCanceled == false) && (task.Value.IsFaulted == false)).Any() == false)
                {
                    return;
                }

                if (m_SourceConstructionSyncEvent == null)
                {
                    m_SourceConstructionSyncEvent = new(false);
                }

                waitTarget = m_SourceConstructionSyncEvent;
            }

            // TODO Infinite eww?
            waitTarget?.Wait();

            lock (m_SourceConstructionLock)
            {
                m_SourceConstructionSyncEvent?.Dispose();
                m_SourceConstructionSyncEvent = null;
            }
        }

        public void RegisterSource(IContentSource source)
        {
            if (source == null)
            {
                m_Logger.LogError("Source registration attempted for empty source.");

                return;
            }

            lock (m_SourceLock)
            {
                m_Sources = new List<IContentSource>(m_Sources)
                {
                    source
                };
            }
        }

        public bool RegisterAsyncSource(ICacheableContentSourceFactory factory, IVolumeContext.ConstructSourceViaApiDelegate createSource)
        {
            m_Logger.LogInformation("Registering content source...");

            int token = Interlocked.Increment(ref m_NextSourceToken);

            Task<bool> task = new(() =>
            {
                IContentSource? source = null;

                try
                {
                    source = createSource.Invoke(m_ServerApiService, GetLocalContext(), m_CancellationTokenSource.Token);

                    if (m_CancellationTokenSource.IsCancellationRequested)
                    {
                        m_Logger.LogWarning("Content source '{Source}' construction cancelled", factory.GetSourceIdentification());
                    }
                    else if (source == null)
                    {
                        m_Logger.LogError("Content source '{Source}' construction failed (cancelled: {Cancelled})", factory.GetSourceIdentification(), m_CancellationTokenSource.IsCancellationRequested);
                    }
                    else
                    {
                        m_Logger.LogInformation("Content source '{Source}' constructed: {SourceDetails}", factory.GetSourceIdentification(), factory.GetSourceDetails());

                        RegisterSource(source);
                    }
                }
                catch (Exception exception)
                {
                    m_Logger.LogError("Content source '{Source}' construction failed: {Exception}", factory.GetSourceIdentification(), exception);
                }
                finally
                {
                    lock (m_SourceConstructionLock)
                    {
                        m_SourceConstructions.Remove(token);

                        if (m_SourceConstructions.Any() == false)
                        {
                            m_SourceConstructionSyncEvent?.Set();
                        }
                    }
                }

                return source != null;
            });

            lock (m_SourceConstructionLock)
            {
                if (m_CancellationTokenSource.IsCancellationRequested)
                {
                    return false;
                }

                m_SourceConstructions.Add(token, task);
            }

            task.Start();

            return true;
        }

        public async Task<bool> RegisterSourceAsync(ICacheableContentSourceFactory factory, IVolumeContext.ConstructSourceViaApiDelegate createSource)
        {
            int token = Interlocked.Increment(ref m_NextSourceToken);

            Task<bool> task = new(() =>
            {
                // TODO: Add cancellation support!
                IContentSource? source = createSource.Invoke(m_ServerApiService, GetLocalContext(), m_CancellationTokenSource.Token);

                if (source != null)
                {
                    RegisterSource(source);
                }

                // TODO This should be done in _finally_ clause
                lock (m_SourceConstructionLock)
                {
                    m_SourceConstructions.Remove(token);

                    if (m_SourceConstructions.Any() == false)
                    {
                        m_SourceConstructionSyncEvent?.Set();
                    }
                }

                return source != null;
            });

            lock (m_SourceConstructionLock)
            {
                if (m_CancellationTokenSource.IsCancellationRequested)
                {
                    return false;
                }

                m_SourceConstructions.Add(token, task);
            }

            task.Start();

            return await task;
        }
        public void RegisterSource(IRemoteContentSource source)
        {
            if (source == null)
            {
                m_Logger.LogError("Source registration attempted for empty source.");

                return;
            }

            lock (m_SourceLock)
            {
                m_RemoteSources = new List<IRemoteContentSource>(m_RemoteSources)
                {
                    source
                };
            }
        }

        public void RegisterSource(RemoteContentSourceDescriptorBase source)
        {
            if (source is MetaDataProxyInformationSourceDescriptor metaDataSource)
            {
                RegisterSource(new MetadataProxyInformationSource(metaDataSource.Server, metaDataSource.ProxyUri));
            }
            else if (source is ServerInformationSourceDescriptor serverSource)
            {
                RegisterSource(new ServerInformationSource(serverSource.Server, m_ServerApiService, m_Logger));
            }
        }

        private IContentSourceBuilder m_ContentSourceFactory;

        public void RegisterSource(ContentSourceDescriptorBase descriptor, IUnbufferedDiskContentCache2? p4ImageCache, bool RequireCachedContent)
        {
            m_ContentSourceFactory.RegisterSource(this, descriptor, p4ImageCache, RequireCachedContent);
        }
    }
}
