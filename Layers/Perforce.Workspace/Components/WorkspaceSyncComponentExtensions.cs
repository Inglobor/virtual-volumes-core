using Microsoft.Extensions.Logging;

using WW.VV.Common;
using WW.VV.Core;

namespace WW.VV.Layers.Perforce.Workspace.Components
{
    public static class WorkspaceSyncComponentExtensions
    {
        public static bool SynchronizeWorkspace(this IVolume volume, string? layerName, uint revision, ILogger logger)
        {
            WorkspaceSyncComponent? component = volume.GetComponentByType<WorkspaceSyncComponent>((c) => (layerName == null) || (c.Layer.Name == layerName));

            if (component == null)
            {
                return false;
            }

            return component.Synchronize(logger, revision);
        }
    }
}
