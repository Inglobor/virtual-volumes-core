using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

using System.ComponentModel.DataAnnotations;

using WW.VV.Common;
using WW.VV.Core.Services;
using WW.VV.Layers.Perforce.Workspace.Components;

namespace WW.VV.Core.Components
{
    /// <summary>
    /// Controller for /?/?/WorkspaceSync? endpoint.
    /// </summary>
    /*public? */
    [ApiController]
    [Route("[Controller]")]
    public class WorkspaceSyncController : ControllerBase
    {
        private readonly IVolumeManagerService m_VolumeManagerService;
        private readonly ILogger m_Logger;

        public WorkspaceSyncController(IVolumeManagerService volumeManagerService, ILogger<WorkspaceSyncController> logger)
        {
            m_VolumeManagerService = volumeManagerService;
            m_Logger = logger;
        }

        [HttpPost]
        [Route("/api/v1/WorkspaceSync/Synchronize")]
        public async Task<ActionResult<SynchronizeWorkspaceResponse>> SynchronizeAsync([FromQuery][Required] string volumeToken, [FromQuery][Required] uint revision)
        {
            // TODO: Proper volume identifier + interface to volume manager to get volume from and pass this request to
            // throw new NotImplementedException();
            IVolume? volume = m_VolumeManagerService.GetVolume(volumeToken);

            if (volume == null)
            {
                return new SynchronizeWorkspaceResponse();
            }

            if (volume.SynchronizeWorkspace(null, revision, m_Logger) == false)
            {

            }

            return new SynchronizeWorkspaceResponse();
        }
    }

    public class SynchronizeWorkspaceResponse
    {
    }

}
