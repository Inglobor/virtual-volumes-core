using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using System.Text.Json;

using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Hosting.Common;
using WW.VV.Hosting.Server.Services.VolumeManagement;
using WW.VV.Hosting.Server.Support;

namespace WW.VV.Hosting.Server.Controllers
{
    /// <summary>
    /// Provides endpoints for metadata-oriented queries ~ canonical file sources etc.
    /// </summary>
    [ApiController]
    [Route("[controller]")]
    public class VolumeManagementController : ControllerBase, IDisposable
    {
        private readonly ILogger<VolumeManagementController> m_Logger;
        private bool m_DisposedValue;

        private readonly Service m_VolumeManagementService;
        private readonly IServiceProvider m_ServiceProvider;

        public VolumeManagementController(ILogger<VolumeManagementController> logger, IOptions<ServerSettings> settings, Service volumeManagementService, IServiceProvider serviceProvider)
        {
            m_Logger = logger;

            m_VolumeManagementService = volumeManagementService;
            m_ServiceProvider = serviceProvider;
        }

        [HttpGet]
        public string Get()
        {
            return "`CAV lives again` service";
        }

        [HttpGet("/api/v1/volume")]
        public ActionResult<MountResponse> GetVolume([FromQuery] string clientTag)
        {
            if (clientTag == null)
            {
                m_Logger.LogInformation("Received invalid query request");

                return Problem(detail: "Invalid request");
            }

            m_Logger.LogInformation("Received get request: {Tag}", clientTag);

            MountResponse? response = m_VolumeManagementService.GetVolumeByTag(clientTag);

            if (response == null)
            {
                return NotFound();
            }
            else
            {
                return Ok(response);
            }
        }

        [HttpGet("/api/v1/volumes")]
        public ActionResult<VolumeInfoResponse> GetVolumes()
        {
            m_Logger.LogInformation("Received GetVolumes request");

            VolumeInfoResponse? response = m_VolumeManagementService.GetVolumes();

            if (response == null)
            {
                return Problem();
            }
            else
            {
                return Ok(response);
            }
        }

        [HttpPost("/api/v1/volume")]
        public ActionResult<MountResponse> MountVolume([FromBody] MountRequest request)
        {
            if (request == null)
            {
                m_Logger.LogInformation("Received invalid mount request");

                return Problem(detail: "Invalid request");
            }

            m_Logger.LogInformation("Received mount request: {Path}", request.Configuration?.Host?.MountPath);

            MountResponse? response = m_VolumeManagementService.MountVolume(request);

            if (response == null)
            {
                return Problem(detail: "Volume mount failed");
            }
            else
            {
                return Ok(response);
            }
        }

        [HttpPost("/api/v1/volume_raw")]
        public ActionResult<MountResponse> MountVolumeRaw([FromBody] string rawRequest)
        {
            if (rawRequest == null)
            {
                m_Logger.LogInformation("Received invalid mount request");

                return Problem(detail: "Invalid request");
            }

            JsonSerializerOptions ops = new JsonSerializerOptions() { TypeInfoResolver = JsonDeserializationHelpers.GetTypeResolver(m_ServiceProvider) };
            MountRequest? request = JsonSerializer.Deserialize<MountRequest>(rawRequest, ops);

            if (request == null)
            {
                m_Logger.LogInformation("Received invalid mount request");

                return Problem(detail: "Invalid request");
            }

            m_Logger.LogInformation("Received mount request: {Path}", request.Configuration?.Host?.MountPath);

            MountResponse? response = m_VolumeManagementService.MountVolume(request);

            if (response == null)
            {
                return Problem(detail: "Volume mount failed");
            }
            else
            {
                return Ok(response);
            }
        }

        // TODO: This should be delete, but delete should not have body? Time for gRPC :D
        [HttpPost("/api/v1/volume_delete")]
        public async Task<ActionResult<ApiReturnValue>> UmountVolume([FromBody] UnmountRequest content)
        {
            try
            {
                ApiReturnValue? response = await m_VolumeManagementService.UnmountVolumeAsync(content);

                if (response == null)
                {
                    return Problem("Internal service error");
                }
                else
                {
                    return Ok(response);
                }
            }
            catch (Exception ex)
            {
                m_Logger.LogError("Volume crashed during unmount: {Error}", ex);

                return Problem("Internal service error");
            }
        }

        /// <summary>
        /// Deletes all volumes. This should not be enabled in production builds.
        /// </summary>
        [HttpDelete("/api/v1/volumes")]
        public async Task<ActionResult<ApiReturnValue>> UmountAllVolumesAsync()
        {
            try
            {
                ApiReturnValue? response = await m_VolumeManagementService.UnmountVolumesAsync();

                if (response == null)
                {
                    return Problem("Internal service error");
                }
                else
                {
                    return Ok(response);
                }
            }
            catch (Exception ex)
            {
                m_Logger.LogError("Volume crashed during unmount: {Error}", ex);

                return Problem("Internal service error");
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                }

                m_DisposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
