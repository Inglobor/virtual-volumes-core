using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading.Tasks;

using WW.Common.PathExpressions;
using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.PerforceMirror
{
    /// <summary>
    /// Implements read-only layer providing static content.
    /// </summary>
    public class Layer: WW.VV.Core.LayerBase
    {
        private DirectoryNode m_Root;
        internal Content.Perforce.ContentServer.IContentServer ContentServer { get; init; }
        private bool m_DisposeContentServer = false;

        public bool IsStream => ((TypedConfiguration.Type == SourceType.Stream) || (TypedConfiguration.Type == SourceType.StreamDescriptor));

        class ServerContextFactory : ISubContextFactory
        {
            private IContentServerRequestContextFactory m_CsRcFactory;

            public ServerContextFactory(IContentServerRequestContextFactory csRcFactory)
            {
                m_CsRcFactory = csRcFactory;
            }

            public ISubContext Create()
            {
                return new SubContext(m_CsRcFactory.Create());
            }
        }

        private int m_LayerRequestSubContextIndex;

        internal SubContext GetSubContext(IoRequestContext context)
        {
            return context.GetSubContext<SubContext>(m_LayerRequestSubContextIndex);
        }

        public Layer(Volume owner, uint order, Content.Perforce.ContentServer.IContentServer contentServer) :
            base(owner, order)
        {
            IContentServerRequestContextFactory rcFactory = contentServer.GetRequestContextFactory();

            m_LayerRequestSubContextIndex = owner.RegisterFactory(new ServerContextFactory(rcFactory));
            ContentServer = contentServer;
        }

        protected Configuration0 TypedConfiguration => (m_Configuration as Configuration0);

        public uint Revision => TypedConfiguration.ChangeListRevision;
        public ConnectionConfiguration Server => TypedConfiguration.Server;
        public bool IsReadOnly => TypedConfiguration.ReadOnlyFiles;

        public void Initialize(Configuration0 configuration)
        {
            base.BaseInitialize(configuration);

            string root = configuration.Type switch {
                SourceType.Path => configuration.DepotPath,
                SourceType.Stream => configuration.StreamName,
                SourceType.StreamDescriptor => configuration.Descriptor.StreamPath
            };

            m_Root = new DirectoryNode(this, root);
        }

        public override IVolumeObjectInfo? TryGetVolumeObjectInfo(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, bool allowPathCreation, out VOIQueryResult queryResult, uint depth)
        {
            return m_Root.TryGetAccessor(context, layerPath, accessFlags, shareMode, disposition, options, out queryResult, depth);
        }

        public override IoRequestResult GetEntriesByPath(IoRequestContext ioRequestContext, CanonicObjectPath canonicObjectPath, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos, out bool terminalNode)
        {
            terminalNode = false;

            PathCompatibilityResult result = base.GetLayerPath(canonicObjectPath, out var layerSpecificPath);

            if (result == PathCompatibilityResult.Mismatch)
            {
                // Nothing to process here
                return IoRequestResult.Success;
            }

            if (result == PathCompatibilityResult.LayerPrefix)
            {
                base.GetEntryForLayerPrefix(ioRequestContext, canonicObjectPath, infos);

                return IoRequestResult.Success;
            }

            return m_Root.GetEntriesByPathIntern(ioRequestContext, layerSpecificPath, infos);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (m_Root != null)
                {
                    m_Root.Dispose();
                    m_Root = null;
                }

                if (m_DisposeContentServer)
                {
                    ContentServer.Dispose();
                    // ContentServer = null;
                }
            }

            base.Dispose(disposing);
        }

        internal const ulong LocalIdTag = 0xf000000000000000;

        protected uint m_NextLocalObjectID = 1;

        internal uint GetNextLocalObjectID()
        {
            return Interlocked.Increment(ref m_NextLocalObjectID);
        }

        public override void OnBackgroundTasksTick()
        {
            base.OnBackgroundTasksTick();

            if (m_DisposeContentServer)
            {
                ContentServer.OnBackgroundTasksTick();
            }
        }

        public static LayerBase CreateLayer(Volume owner, Configuration0 layerConfiguration, IContentServer? contentServer, bool contentServerIsPrivate = false)
        {
            switch (layerConfiguration.Type)
            {
                case SourceType.Path:
                    {
                        var layer = new WW.VV.Layers.PerforceMirror.Layer(owner, 0, contentServer!);

                        layer.Initialize(layerConfiguration);
                        layer.m_DisposeContentServer = contentServerIsPrivate;

                        return layer;
                    }
                case SourceType.Stream:
                case SourceType.StreamDescriptor:
                    {
                        StreamDescriptor? descriptor;

                        if (layerConfiguration.Type == SourceType.StreamDescriptor)
                        {
                            descriptor = layerConfiguration.Descriptor;

                            if (descriptor == null)
                            {
                                owner.Logger.LogError("Invalid stream descriptor provided");

                                throw new InvalidOperationException("Failed to get stream information");
                            }
                        }
                        else
                        {
                            P4ServerApiComponent? p4ServerApiComponent = owner.GetComponentByType<P4ServerApiComponent>(createIfNeeded: true);

                            descriptor = p4ServerApiComponent.Api.GetStream(layerConfiguration.Server.ServerAddress, layerConfiguration.Server.User, layerConfiguration.Server.Tickets, layerConfiguration.Server.TrustFile, layerConfiguration.StreamName);

                            if (descriptor == null)
                            {
                                owner.Logger.LogError("Failed to get stream information for stream '{StreamPath}'", layerConfiguration.StreamName);

                                throw new InvalidOperationException("Failed to get stream information");
                            }
                        }

                        var layer = new WW.VV.Layers.PerforceMirror.Layer(owner, 0, contentServer!);

                        layer.Initialize(layerConfiguration);
                        layer.m_DisposeContentServer = contentServerIsPrivate;

                        return layer;
                    }
                default:
                    break;
            }

            throw new NotSupportedException();
        }

        public override bool Flush(IoRequestContext ioRequestContext)
        {
            m_Root?.Finalize0(ioRequestContext);

            return true;
        }
    }
}
