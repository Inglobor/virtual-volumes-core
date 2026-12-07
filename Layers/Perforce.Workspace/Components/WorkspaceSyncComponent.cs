using Microsoft.Extensions.Logging;

using WW.VV.Common.Components;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;

namespace WW.VV.Layers.Perforce.Workspace.Components
{
    internal class WorkspaceSyncComponent : IVolumeComponent
    {
        private readonly Volume m_Volume;
        private readonly Layer m_Layer;
        private readonly IContentApi m_P4ContentApiService;
        private bool disposedValue;

        public Layer Layer => m_Layer;

        public WorkspaceSyncComponent(Volume owningVolume, Layer layer)
        {
            m_Volume = owningVolume;
            m_Layer = layer;

            // TODO: This should be "sort of DI" service container-based construction-if-needed
            P4ServerApiComponent? p4ServerApiComponent = owningVolume.GetComponentByType<P4ServerApiComponent>(createIfNeeded: true);

            m_P4ContentApiService = p4ServerApiComponent.Api;
        }

        /// <summary>
        /// Synchronizes workspace to desired changelist and updates the volume to match workspace's new content state.
        /// </summary>
        /// <returns>True iff volume was synchronized successfully.</returns>
        internal bool Synchronize(ILogger logger, uint revision)
        {
            logger.LogInformation("Starting workspace synchronization for layer {LayerName}", m_Layer.Name);

            VolumeSyncComponent? vsComponent = m_Volume.GetComponentByType<VolumeSyncComponent>((c) => object.ReferenceEquals(c.Layer, m_Layer));

            if (vsComponent == null)
            {
                logger.LogError("Cannot synchronize workspace for layer {LayerName}: could not find volume synchronization component", m_Layer.Name);

                return false;
            }

            logger.LogInformation("Running volume synchronization for layer {LayerName}", m_Layer.Name);

            if (vsComponent.Synchronize(logger) == false)
            {
                logger.LogError("Cannot synchronize workspace for layer {LayerName}: could not perform volume synchronization", m_Layer.Name);

                return false;
            }

            logger.LogInformation("Running workspace synchronization for layer {LayerName}", m_Layer.Name);

            // Update the workspace to target revision
            if (m_P4ContentApiService.UpdateWorkspaceOnServer(Layer.Server, Layer.WorkspaceName, revision) == false)
            {
                logger.LogError("Cannot synchronize workspace for layer {LayerName}: could not perform P4 workspace update on server", m_Layer.Name);

                return false;
            }

            logger.LogInformation("Updating content source for layer {LayerName}", m_Layer.Name);

            // Update layer's content source
            if (vsComponent.UpdateLayerContentSource(logger) == false)
            {
                logger.LogError("Cannot synchronize workspace for layer {LayerName}: could not update layer's content source after server-side workspace update", m_Layer.Name);

                return false;
            }

            logger.LogInformation("Synchronized workspace for layer {LayerName} to revision '{Revision}'", m_Layer.Name, revision);

            return true;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                }

                disposedValue = true;
            }
        }
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
