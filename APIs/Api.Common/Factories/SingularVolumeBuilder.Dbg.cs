using Microsoft.Extensions.Logging;

using WW.VV.Adapters.Common;
using WW.VV.Api.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core.APIs;

namespace WW.VV.Api.Factories
{
    /// <summary>
    /// Configurables pertaining to debug functionality.
    /// </summary>
    public partial class SingularVolumeBuilder
    {
        public IVolumeBuilder WithDbgKeepFrameContent()
        {
            // WW.VV.Core.Stores.StorageManager.SetKeepResolvedFrames(true);
            m_RuntimeConfiguration.KeepResolvedFrameContent = true;

            return this;
        }

        public IVolumeBuilder WithDbgKeepFrameMeta()
        {
            // WW.VV.Core.Stores.StorageManager.SetKeepResolvedFrames(true, null);
            m_RuntimeConfiguration.KeepResolvedFrameMeta = true;

            return this;
        }
    }
}
