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
using WW.VV.Layers.Perforce.Workspace.Components;

namespace WW.VV.Layers.Perforce.Workspace
{
    /// <summary>
    /// Implements read-only layer providing static content.
    /// </summary>
    public class Layer: WW.VV.Core.LayerBase
    {
        private DirectoryNode m_Root;
        internal Content.Perforce.ContentServer.IContentServer ContentServer { get; set; }
        private bool m_DisposeContentServer = false;

        class ServerContextFactory: ISubContextFactory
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

        internal Configuration.Configuration TypedConfiguration => (m_Configuration as Configuration.Configuration);

        public ConnectionConfiguration Server => TypedConfiguration.Server;
        public bool IsReadOnly => TypedConfiguration.ReadOnlyFiles;
        public string WorkspaceName => TypedConfiguration.WorkspaceName;

        public string RootDepotPath => m_Root.NodePrefix;

        public void Initialize(Configuration.Configuration configuration)
        {
            base.BaseInitialize(configuration);

            m_Root = new DirectoryNode(this);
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

            ContentServer.OnBackgroundTasksTick();
        }

        /// <summary>
        /// If set the layer is not supposed to include content from external sources (e.g. stream definition). This is a hack to prevent shelve layer from taking in content it should not include.
        /// </summary>
        internal bool HackFixedContent { get; init; }

        public static LayerBase CreateLayer(Volume owner, Configuration.Configuration layerConfiguration, IContentServer? contentServer, bool contentServerIsPrivate = false, bool hackFixedContent = false)
        {
            var layer = new WW.VV.Layers.Perforce.Workspace.Layer(owner, 0, contentServer!) { HackFixedContent = hackFixedContent };

            layer.Initialize(layerConfiguration);
            layer.m_DisposeContentServer = contentServerIsPrivate;

            owner.RegisterComponent(new VolumeSyncComponent(owner, layer));
            owner.RegisterComponent(new WorkspaceSyncComponent(owner, layer));

            return layer;
        }

        internal void CollectObjectsWithHandles(IoRequestContext ioRequestContext, List<ChildNode> objectsWithHandles)
        {
            m_Root.CollectObjectsWithHandles(ioRequestContext, objectsWithHandles);
        }

        internal void ResetContent(VolumeContext updatedVolumeCS, List<ChildNode> objectsWithHandles, out VolumeContext oldVolumeCS)
        {
            oldVolumeCS = (VolumeContext) ContentServer;

            ContentServer = updatedVolumeCS;
            m_Root = new DirectoryNode(this);

            ZombieObjects zombieObjects = new(objectsWithHandles);

            lock (m_ZombieSets)
            {
                m_ZombieSets.Add(zombieObjects);
            }
        }

        /// <summary>
        /// Resolves matching content between this layer and workspace layer.
        /// </summary>
        /// <param name="ioRequestContext">Context.</param>
        /// <param name="volumePath">Volume path to resolve.</param>
        /// <param name="localLayer">Local layer to resolve against.</param>
        /// <param name="workspaceLayerDepth">Length of the path suffix specific to workspace layer.</param>
        /// <param name="localLayerDepth">Length of the path suffix specific to local layer.</param>
        internal bool Resolve(IoRequestContext ioRequestContext, LocalContentModificationTracker changeTracker, CanonicObjectPath volumePath, Local.Layer localLayer, int workspaceLayerDepth, int localLayerDepth)
        {
            // Hand this over to actual directory node corresponding to the target path
            CanonicObjectPathElement? workspaceLayerPath = volumePath.GetSubPath((uint)(volumePath.Depth - workspaceLayerDepth));
            DirectoryNode? startingNode = m_Root.GetNodeByPath(ioRequestContext, workspaceLayerPath);

            if (startingNode == null)
            {
                Volume.Logger.LogError("Unexpected: node not found when resolving path '{Path}'", volumePath);

                return false;
            }

            CanonicObjectPathElement? layerPath = volumePath.GetSubPath((uint)(volumePath.Depth - localLayerDepth));
            
            return startingNode.RevertLocalLayerMatches(ioRequestContext, changeTracker, localLayer, CanonicObjectPathBuilder.ToCanonicObjectPath(layerPath));
        }

        private class ZombieObjects
        {
            public List<ChildNode> Zombies { get; init; }

            public ZombieObjects(List<ChildNode> zombies)
            {
                Zombies = zombies;
            }
        }

        private List<ZombieObjects> m_ZombieSets = new();
    }
}
