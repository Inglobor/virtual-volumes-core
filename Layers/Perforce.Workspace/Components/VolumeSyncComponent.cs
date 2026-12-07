using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

using WW.VV.Common;
using WW.VV.Common.Cache2;
using WW.VV.Common.Components;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Components;

namespace WW.VV.Layers.Perforce.Workspace.Components
{
    /// <summary>
    /// This represents component responsible for volume sync functionality. Volume sync is the sycnhronization of volume state to workspace state.
    /// </summary>
    internal class VolumeSyncComponent: IVolumeComponent
    {
        private readonly Volume m_Volume;
        private readonly Layer m_Layer;

        public Layer Layer => m_Layer;

        public VolumeSyncComponent(Volume owningVolume, Layer layer)
        {
            m_Volume = owningVolume;
            m_Layer = layer;
        }

        /// <summary>
        /// Synchronizes volume to current state of the workspace used as the source for component's layer.
        /// </summary>
        /// <returns>True iff volume was synchronized successfully.</returns>
        /// <remarks>
        /// The synchronization makes sure contents of the layer reflect current state og the workspace and that local layer objects - if any - matching underlying workspace source content are nullified or deriving content from the workspace layer.
        /// </remarks>
        internal bool Synchronize(ILogger logger)
        {
            if (UpdateLayerContentSource(logger) == false)
            {
                return false;
            }

            return DissolveLocalMatches(logger);
        }

        internal bool DissolveLocalMatches(ILogger logger)
        {
            IoRequestContext ioRequestContext = m_Volume.CreateRequestContext();

            m_Volume.GetContext(ioRequestContext, out ContextFlags flags);

            try
            {
                // Objects need to be altered to be able to "survive" placement in zombie list..?

                // Now go through stuff in local layer vs. this layer and nullify objects which match
                ScaffoldingNode scaffoldingRoot = new();

                scaffoldingRoot.AddWorkspaceLayer(Layer, Layer.Path?.Root);

                foreach (Local.Layer layer in m_Volume.GetLayers().OfType<WW.VV.Layers.Local.Layer>())
                {
                    scaffoldingRoot.AddLocalLayer(layer, layer.Path?.Root);
                }

                // TODO: Do something with it after collection
                LocalContentModificationTracker changeTracker = new(logger);

                try
                {
                    CanonicObjectPath path = CanonicObjectPath.CreateCacheable();
                    bool resolveSuccessful = scaffoldingRoot.Resolve(ioRequestContext, m_Volume, changeTracker, path);

                    return resolveSuccessful;
                }
                finally
                {
                    ioRequestContext.PopHLocks(ioRequestContext);
                }
            }
            finally
            {
                m_Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        internal bool UpdateLayerContentSource(ILogger logger)
        {
            // - Fetch current version of the workspace to off-location/as new CS/...
            logger.LogInformation("Constructing updated workspace content...");

            VolumeContext updatedVolumeCS = Factory.ConstructVolumeContentServer(this.Layer.ContentServer.LocalServer, this.Layer.ContentServer.P4ImageCache, m_Volume, Layer.TypedConfiguration, true);

            // logger.LogInformation("Updated workspace content initializing...");
            logger.LogInformation("Updated workspace content initialized (not waiting for pending initializations).");

            using IoRequestContext ioRequestContext = m_Volume.CreateRequestContext();

            m_Volume.GetContext(ioRequestContext, out ContextFlags flags);

            try
            {
                // - Acquire global HLock
                ioRequestContext.LockHierarchyRootNode(m_Volume.RootLockContext, LockMode.Write);

                try
                {
                    // - Collect objects with pending handles from the layer and place them to zombie list
                    // - Drop contents of the layer
                    // - Alter the content server providing content for the layer with new CS
                    List<ChildNode> objectsWithHandles = new();

                    Layer.CollectObjectsWithHandles(ioRequestContext, objectsWithHandles);
                    Layer.ResetContent(updatedVolumeCS, objectsWithHandles, out VolumeContext oldVolumeCS);

                    VolumeContextComponent? component = m_Volume.GetComponentByType<VolumeContextComponent>((vcc) => object.ReferenceEquals(vcc.VolumeContext, oldVolumeCS));

                    if (component == null)
                    {
                        // !!!
                    }
                    else
                    {
                        component.UpdateContext(updatedVolumeCS);
                    }
                }
                finally
                {
                    // - Release global HLock
                    ioRequestContext.PopHLocks(ioRequestContext);
                }
            }
            finally
            {
                m_Volume.ReleaseContext(ioRequestContext, flags);
            }

            return true;
        }
        public void Dispose()
        {
        }
    }

    class ScaffoldingNode
    {
        public ScaffoldingNode? Parent { get; set; }
        public Dictionary<CanonicObjectName, ScaffoldingNode> Children = new();
        public Local.Layer? LocalLayer { get; set; }
        public Layer? WorkspaceLayer { get; set; }
        public CanonicObjectName? Name { get; private set; }

        public void AddWorkspaceLayer(Layer layer, CanonicObjectPathElement? root)
        {
            if (root == null)
            {
                WorkspaceLayer = layer;

                return;
            }

            if (Children.TryGetValue(root.Content, out ScaffoldingNode? child) == false)
            {
                Children[root.Content] = child = new() { Parent = this, Name = root.Content };
            }

            child.AddWorkspaceLayer(layer, root.Next);
        }
        public void AddLocalLayer(Local.Layer layer, CanonicObjectPathElement? root)
        {
            if (root == null)
            {
                LocalLayer = layer;

                return;
            }

            if (Children.TryGetValue(root.Content, out ScaffoldingNode? child) == false)
            {
                Children[root.Content] = child = new() { Parent = this, Name = root.Content };
            }

            child.AddLocalLayer(layer, root.Next);
        }

        private Layer? EffectiveWorkspaceLayer => (WorkspaceLayer ?? Parent?.EffectiveWorkspaceLayer);
        private int EffectiveWorkspaceLayerDepth => (WorkspaceLayer != null) ? 0 : (1 + (Parent?.EffectiveWorkspaceLayerDepth ?? 0));

        private Local.Layer? EffectiveLocalLayer => (LocalLayer ?? Parent?.EffectiveLocalLayer);
        private int EffectiveLocalLayerDepth => (LocalLayer != null) ? 0 : (1 + (Parent?.EffectiveLocalLayerDepth ?? 0));

        internal bool Resolve(IoRequestContext ioRequestContext, Volume volume, LocalContentModificationTracker changeTracker, CanonicObjectPath path)
        {
            // Lock TOP level, for write. I don't want anyone to change anything in the volume while the resolve is pending.
            if (Parent == null)
            {
                ioRequestContext.LockHierarchyRootNode(volume.RootLockContext, LockMode.Write);
            }
            else
            {
                Debug.Assert(Name != null, $"{nameof(Name)} expected to be non-null in scaffolding node with a parent.");

                // ioRequestContext.LockHierarchySubNode(Name, LockMode.Read);
            }

            try
            {
                if ((EffectiveWorkspaceLayer != null) && (EffectiveLocalLayer != null))
                {
                    // TODO: Match actual layer contents recursively
                    bool subResult = EffectiveWorkspaceLayer.Resolve(ioRequestContext, changeTracker, path, EffectiveLocalLayer, EffectiveWorkspaceLayerDepth, EffectiveLocalLayerDepth);

                    if (subResult == false)
                    {
                        return false;
                    }
                }

                foreach (var child in Children)
                {
                    path.Append(child.Key);
                    child.Value.Resolve(ioRequestContext, volume, changeTracker, path);
                    path.InPlaceTrimEnd();
                }
            }
            finally
            {
                ioRequestContext.PopHLock(ioRequestContext);
            }

            return true;
        }
    }

    public static class VolumeSyncComponentExtensions
    {
        public static bool SynchronizeVolume(this IVolume volume, string? layerName, ILogger logger)
        {
            VolumeSyncComponent? component = volume.GetComponentByType<VolumeSyncComponent>((c) => (layerName == null) || (c.Layer.Name == layerName));

            if (component == null)
            {
                return false;
            }

            return component.Synchronize(logger);
        }
    }

}
