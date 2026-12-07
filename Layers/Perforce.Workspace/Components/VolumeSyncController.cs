using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

using System.ComponentModel.DataAnnotations;

using WW.VV.Common;
using WW.VV.Core.Services;
using WW.VV.Layers.Perforce.Workspace.Components;

namespace WW.VV.Core.Components
{
    /// <summary>
    /// Controller for /?/?/VolumeSync? endpoint.
    /// </summary>
    /*public? */
    [ApiController]
    [Route("[Controller]")]
    public class VolumeSyncController: ControllerBase
    {
        private readonly IVolumeManagerService m_VolumeManagerService;
        private readonly ILogger m_Logger;

        public VolumeSyncController(IVolumeManagerService volumeManagerService, ILogger<VolumeSyncController> logger)
        {
            m_VolumeManagerService = volumeManagerService;
            m_Logger = logger;
        }

        [HttpPost]
        [Route("/api/v1/VolumeSync/Synchronize")]
        public async Task<ActionResult<SynchronizeVolumeResponse>> SynchronizeAsync([FromQuery][Required] string volumeToken)
        {
            // TODO: Proper volume identifier + interface to volume manager to get volume from and pass this request to
            // throw new NotImplementedException();
            IVolume? volume = m_VolumeManagerService.GetVolume(volumeToken);

            if (volume == null)
            {
                return new SynchronizeVolumeResponse();
            }

            if (volume.SynchronizeVolume(null, m_Logger) == false)
            {

            }

            return new SynchronizeVolumeResponse();
        }
    }

    public class SynchronizeVolumeResponse
    {
    }

}
