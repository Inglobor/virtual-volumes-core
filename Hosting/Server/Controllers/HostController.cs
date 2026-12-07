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
    public class HostController : ControllerBase, IDisposable
    {
        private readonly ILogger<HostController> m_Logger;
        private bool m_DisposedValue;

        public HostController(ILogger<HostController> logger, IOptions<ServerSettings> settings)
        {
            m_Logger = logger;
        }

        [HttpGet]
        public string Get()
        {
            return "Host service";
        }

        [HttpPost("/api/v1/host/gc")]
        public ActionResult<GcResponse> RunGc([FromBody] GcRequest request)
        {
            if (request == null)
            {
                m_Logger.LogInformation("Received invalid GC request");

                return Problem(detail: "Invalid request");
            }

            m_Logger.LogInformation("Received GC request");

            System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            System.GC.Collect(2, GCCollectionMode.Forced, false, true);

            return Ok(new GcResponse());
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
