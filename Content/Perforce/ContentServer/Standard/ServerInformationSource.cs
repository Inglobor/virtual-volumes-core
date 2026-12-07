using Microsoft.Extensions.Logging;

using System.Net.Http;

using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Api.Managed.Sources;
using WW.VV.Content.Perforce.Common;


namespace WW.VV.Content.Perforce.ContentServer.Standard
{
    class ServerInformationSource : IRemoteContentSource
    {
        // The source is agnostic in terms of which server to talk to...
        public string ServerAndPort => m_ServerUrl;

        private readonly IContentApi m_ServerApiService;
        private readonly ILogger m_Logger;

        private readonly string m_ServerUrl;

        public ServerInformationSource(string serverUrl, IContentApi serverApiService, ILogger logger)
        {
            m_ServerUrl = serverUrl;

            m_Logger = logger;
            m_ServerApiService = serverApiService;
        }

        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.StructuralInformation;

        public bool EnumerateDirectory(DepotObjectHandle typedHandle, string? explicitPath, out IP4FileSystemObjectInfo[] objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs, out int actualChangelist)
        {
            // TODO: The int cast here, why is the type below 'int'?
            bool result = m_ServerApiService.GetDepotNodeContent(typedHandle.ConnectionConfiguration.ServerAddress, typedHandle.ConnectionConfiguration.User, typedHandle.ConnectionConfiguration.Tickets, typedHandle.ConnectionConfiguration.TrustFile, explicitPath ?? typedHandle.DepotPath, (int) typedHandle.Changelist, 0 /* Since I have no history available */, typedHandle.IsStream, out actualChangelist, out files, out dirs);

            if (result == false)
            {
                objectInfos = Array.Empty<IP4FileSystemObjectInfo>();

                return false;
            }

            // Add the information to the cache
            if (actualChangelist < 0)
            {
                actualChangelist = 0;
                m_Logger.LogWarning("Server returned invalid content revision for '{DepotPath}' as of revision '{Revision}'", typedHandle.DepotPath, typedHandle.Revision);
            }

            var tmpObjectInfos = new List<IP4FileSystemObjectInfo>();

            if (files != null)
            {
                foreach (var file in files)
                {
                    if (file.Change == ChangeType.Delete)
                    {
                        continue;
                    }

                    DateTime fileTime = DateTimeOffset.FromUnixTimeSeconds((long) file.FileChangeTime).UtcDateTime;
                    DateTime clTime = DateTimeOffset.FromUnixTimeSeconds((long) file.ChangelistTime).UtcDateTime;

                    var info = new DummyP4FileInfo(file.TypeFlags, file.DepotPath.Substring(0, file.DepotPath.LastIndexOf('/')))
                    {
                        Name = file.DepotPath[(file.DepotPath.LastIndexOf('/') + 1)..],
                        Length = VolumeContext.GetPlatformFileSize(file),
                        LastWriteTime = clTime,
                        ChangelistTime = fileTime,
                        Revision = file.FileRevision,
                        Changelist = file.Changelist
                    };

                    tmpObjectInfos.Add(info);
                }
            }

            if (dirs != null)
            {
                foreach (var dir in dirs)
                {
                    var info = new DummyP4DirectoryInfo() { Name = dir.Name, LastWriteTime = /*file.FileChangeTime*/DateTime.UtcNow, CreationTime = DateTime.UtcNow, ExplicitDepotPath = dir.DepotPath };

                    tmpObjectInfos.Add(info);
                }
            }

            objectInfos = tmpObjectInfos.ToArray();

            return true;
        }

        public bool EnumerateDirectory(WorkspaceDirectoryHandle typedHandle, out IP4FileSystemObjectInfo[] objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs)
        {
            objectInfos = [];
            files = null;
            dirs = null;

            return false;
        }

        public ContentKey? GetKey(string depotPath, uint revision, uint changelist)
        {
            return null;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
