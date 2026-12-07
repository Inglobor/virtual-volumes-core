using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

using System.ComponentModel.DataAnnotations;

using WW.VV.Core.Services;

namespace WW.VV.Core.Components
{
    /// <summary>
    /// Controller for /?/?/SuspendVolume? endpoint.
    /// </summary>
    /*public? */
    [ApiController]
    [Route("[Controller]")]
    public class SuspendVolumeController: ControllerBase
    {
        private readonly IVolumeManagerService m_VolumeManagerService;
        private readonly ILogger m_Logger;

        public SuspendVolumeController(IVolumeManagerService volumeManagerService, ILogger<SuspendVolumeController> logger)
        {
            m_VolumeManagerService = volumeManagerService;
            m_Logger = logger;
        }

        [HttpPost]
        [Route("/api/v1/SuspendVolume/Suspend")]
        public async Task<ActionResult<SuspendResponse>> SuspendAsync([FromQuery][Required] string volumeToken)
        {
            // TODO: Proper volume identifier + interface to volume manager to get volume from and pass this request to
            m_Logger.LogInformation("SuspendAsync: suspending volume '{Volume}'...", volumeToken);

            return new ActionResult<SuspendResponse>(new SuspendResponse());
        }

        [HttpPost]
        [Route("/api/v1/SuspendVolume/Resume")]
        public async Task<ActionResult<ResumeResponse>> ResumeAsync([FromQuery][Required] string volumeToken)
        {
            // TODO: Proper volume identifier + interface to volume manager to get volume from and pass this request to
            m_Logger.LogInformation("ResumeAsync: resuming volume '{Volume}'...", volumeToken);

            return new ActionResult<ResumeResponse>(new ResumeResponse());
        }
    }
}
