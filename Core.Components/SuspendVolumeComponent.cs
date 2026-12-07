using Microsoft.Extensions.Logging;

using WW.VV.Common.Components;

namespace WW.VV.Core.Components
{
    /// <summary>
    /// Volume component implementing support for volume IO suspension.
    /// </summary>
    class SuspendVolumeComponent : IVolumeComponent
    {
        private readonly Volume m_Volume;

        public SuspendVolumeComponent(Volume owningVolume)
        {
            m_Volume = owningVolume;
        }

        internal bool SuspendVolume(ILogger logger)
        {
            // TODO this should put the volume to suspended state - affecting ~ stalling or failing ~ IORP context acquisition for all requests

            throw new NotImplementedException();
        }
        internal bool ResumeVolume(ILogger logger)
        {
            throw new NotImplementedException();
        }
        public void Dispose()
        {
        }
    }
}
