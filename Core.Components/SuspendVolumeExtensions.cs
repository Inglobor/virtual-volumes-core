using Microsoft.Extensions.Logging;

namespace WW.VV.Core.Components
{
    /// <summary>
    /// Extension methods to use on the volume to invoke suspend functionality.
    /// </summary>
    public static class SuspendVolumeExtensions
    {
        public static bool Suspend(this Volume volume, ILogger logger)
        {
            SuspendVolumeComponent? component = volume.GetComponentByType<SuspendVolumeComponent>();

            if (component == null)
            {
                return false;
            }

            return component.SuspendVolume(logger);
        }
        public static bool Resume(this Volume volume, ILogger logger)
        {
            SuspendVolumeComponent? component = volume.GetComponentByType<SuspendVolumeComponent>();

            if (component == null)
            {
                return false;
            }

            return component.ResumeVolume(logger);
        }
    }
}
