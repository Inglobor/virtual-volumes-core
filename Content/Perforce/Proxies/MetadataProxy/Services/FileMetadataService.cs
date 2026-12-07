using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using WW.Common;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Proxies.MetadataProxy.Services
{
    /// <summary>
    /// Provides endpoints for metadata-oriented queries ~ canonical file sources etc.
    /// </summary>
    public class FileMetadataService : IDisposable
    {
        private readonly ILogger<FileMetadataService> m_Logger;
        private bool m_DisposedValue;

        private readonly ServerApi m_ServerApi;
        private readonly ProxySettings m_Settings;
        private readonly TickerService m_Ticker;

        public IContentApi ContentApi => m_ServerApi;

        public FileMetadataService(ILogger<FileMetadataService> logger, IOptions<ProxySettings> settings, TickerService tickerService)
        {
            m_Logger = logger;
            m_Settings = settings.Value;
            m_ServerApi = new(logger);
            m_Ticker = tickerService;

            m_Ticker.Tick += Tick;

            ValidateConnectionParameters();

            m_Logger.LogInformation("Created file metadata service for {User}@{Server} (auth: {Tickets}; trust file: {Trust})", m_Settings.P4User, m_Settings.P4Server, m_Settings.P4Tickets, m_Settings.P4Trust);
        }

        private void ValidateConnectionParameters()
        {
            if (string.IsNullOrWhiteSpace(m_Settings.P4Server))
            {
                m_Logger.LogError("P4 server setting is invalid");

                throw new InvalidDataException("P4 server setting is invalid");
            }

            if (string.IsNullOrWhiteSpace(m_Settings.P4User))
            {
                m_Logger.LogError("P4 user setting is invalid");

                throw new InvalidDataException("P4 user setting is invalid");
            }
        }

        public KeyResponse? GetFileKey([FromBody] KeyRequest content)
        {
            bool res = m_ServerApi.GetFileKey(m_Settings.P4Server!, m_Settings.P4User!, m_Settings.P4Tickets, m_Settings.P4Trust, content.DepotPath, (int) content.Revision, out WW.VV.Content.Perforce.ContentServer.FileKey fileKey);

            if (res == false)
            {
                m_Logger.LogError("Could not resolve key for file {File}@{Changelist}", content.DepotPath, content.Revision);

                return null;
            }

            m_Logger.LogInformation("Resolved key for file {File}@{Changelist} to {LbrFile}@{LbrRevision}", content.DepotPath, content.Revision, fileKey.Path, fileKey.Version);

            return new KeyResponse() { LbrPath = fileKey.Path, LbrRevision = fileKey.Version };
        }

        public KeysResponse? GetPathKeys([FromBody] KeysRequest content)
        {
            IReadOnlyList<IDepotFileWithKey>? fileKeys;
            bool res;

            if (content.IsWorkspace)
            {
                // TODO: Log error
                return null;
            }
            else if (content.IsPlainPath == false)
            {
                // Query stream
                res = m_ServerApi.GetStreamKeys(m_Settings.P4Server!, m_Settings.P4User!, m_Settings.P4Tickets, m_Settings.P4Trust, content.DepotPath, (int)content.Revision, out fileKeys);
            }
            else if (content.IsRecursive)
            {
                 res = m_ServerApi.GetSubTreeKeys(m_Settings.P4Server!, m_Settings.P4User!, m_Settings.P4Tickets, m_Settings.P4Trust, content.DepotPath, (int)content.Revision, out fileKeys);
            }
            else
            {
                res = m_ServerApi.GetNodeKeys(m_Settings.P4Server!, m_Settings.P4User!, m_Settings.P4Tickets, m_Settings.P4Trust, content.DepotPath, (int)content.Revision, out fileKeys);
            }

            if ((res == false) || (fileKeys == null))
            {
                m_Logger.LogError("Could not resolve keys for path {File}@{Changelist} ({Recursive})", content.DepotPath, content.Revision, content.IsRecursive ? "recursive" : "just node");

                return null;
            }

            m_Logger.LogInformation("Resolved keys for path {File}@{Changelist}", content.DepotPath, content.Revision);

            return new KeysResponse() { Files = fileKeys.Select(k => new FileKeyInfo() { DepotPath = k.DepotFile, LbrPath = k.LbrPath, LbrRevision = k.LbrRev }).ToArray() };
        }

        public (ReturnValue, WorkspaceKeysResponse?) GetWorkspacePathKeys([FromBody] KeysRequest content)
        {
            if (string.IsNullOrWhiteSpace(content.WorkspaceName))
            {
                return (new(message: "No workspace name provided"), null);
            }

            // Query workspace
            bool res = m_ServerApi.GetWorkspaceKeys(m_Settings.P4Server!, m_Settings.P4User!, m_Settings.P4Tickets, m_Settings.P4Trust, content.WorkspaceName, out IReadOnlyList<IWorkspaceFileWithKey>? fileKeys);

            if ((res == false) || (fileKeys == null))
            {
                m_Logger.LogError("Could not resolve keys for workspace {Workspace}", content.WorkspaceName);

                return (new(result: false, message: "Could not resolve keys for given workspace"), null);
            }

            m_Logger.LogInformation("Resolved keys for workspace {Workspace}", content.WorkspaceName);

            return (ReturnValue.Good, new WorkspaceKeysResponse() { Files = fileKeys.Select(k => new WorkspaceFileKeyInfo() { DepotPath = k.DepotFile, LbrPath = k.LbrPath, LbrRevision = k.LbrRev, Revision = k.Revision }).ToArray() });
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    m_Ticker.Tick -= Tick;
                    m_ServerApi.Dispose();
                }

                m_DisposedValue = true;
            }
        }

        public void Dispose()
        {
            m_Logger.LogInformation("Disposing service {Service}", nameof(FileMetadataService));

            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        private void Tick()
        {
            m_Logger.LogTrace("Ticking P4 server Api component...");

            m_ServerApi.PerformMaintenance();
        }
    }
}
