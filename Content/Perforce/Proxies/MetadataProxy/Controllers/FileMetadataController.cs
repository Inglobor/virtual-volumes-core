using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using WW.Common;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.Proxies.MetadataProxy.Services;

namespace WW.VV.Content.Perforce.Proxies.MetadataProxy.Controllers
{
    /// <summary>
    /// Provides endpoints for metadata-oriented queries ~ canonical file sources etc.
    /// </summary>
    [ApiController]
    [Route("[controller]")]
    public class FileMetadataController : ControllerBase, IDisposable
    {
        private readonly ILogger<FileMetadataController> m_Logger;
        private bool m_DisposedValue;

        private readonly FileMetadataService m_FileMetadataService;

        public FileMetadataController(ILogger<FileMetadataController> logger, IOptions<ProxySettings> settings, FileMetadataService fileMetadataService)
        {
            m_Logger = logger;

            m_FileMetadataService = fileMetadataService;
        }

        [HttpGet]
        public string Get()
        {
            return "P4 metadata proxy service";
        }

        [HttpPost("/api/v1/key")]
        public ActionResult<KeyResponse> GetFileKey([FromBody] KeyRequest content)
        {
            KeyResponse? response = m_FileMetadataService.GetFileKey(content);

            if (response == null)
            {
                return Problem(detail: "P4 Api interop failed");
            }
            else
            {
                return Ok(response);
            }
        }

        [HttpPost("/api/v1/keys")]
        public ActionResult<KeysResponse> GetPathKeys([FromBody] KeysRequest content)
        {
            KeysResponse? response = m_FileMetadataService.GetPathKeys(content);

            if (response == null)
            {
                return Problem(detail: "P4 Api interop failed");
            }
            else
            {
                return Ok(response);
            }
        }

        [HttpPost("/api/v1/workspace_keys")]
        public ActionResult<WorkspaceKeysResponse> GetWorkspacePathKeys([FromBody] KeysRequest content)
        {
            (ReturnValue result, WorkspaceKeysResponse? response) = m_FileMetadataService.GetWorkspacePathKeys(content);

            if (response == null)
            {
                return Problem(detail: result.Message);
            }
            else
            {
                return Ok(response);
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
