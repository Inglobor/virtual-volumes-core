using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Net.Http;

using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Api.Managed.Sources;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;


namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Remote
{
    // TODO: Visibility
    /// <summary>
    /// Remote source providing ad-hoc information on workspace structure (node layout).
    /// </summary>
    public class WorkspaceInformationSource : IRemoteContentSource
    {
        // The source is agnostic in terms of which server to talk to...
        public string ServerAndPort => m_ServerUrl;

        private readonly IContentApi m_P4ContentApiService;
        private ILogger m_Logger;

        private readonly string m_ServerUrl;
        private readonly string m_WorkspaceName;

        public WorkspaceInformationSource(string serverUrl, string workspaceName, IContentApi p4ContentApiService, ILogger logger)
        {
            m_WorkspaceName = workspaceName;

            m_Logger = logger;
            m_P4ContentApiService = p4ContentApiService;
        }

        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.StructuralInformation;

        public bool EnumerateDirectory(DepotObjectHandle typedHandle, string? explicitPath, out IP4FileSystemObjectInfo[] objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs, out int actualChangelist)
        {
            // Debug.Assert(false, "This should never be called???");

            objectInfos = [];

#warning TODO: Why am I using this (non workspace-targeting) API in workspace code??
            // TODO: If I need this call, I'd need _correct_ changelist information as appropriate for the depot handle - default now seems 0 and that is off.
            // TODO: The int cast here, why is the type below 'int'?
            bool result = m_P4ContentApiService.GetDepotNodeContent(typedHandle.ConnectionConfiguration.ServerAddress, typedHandle.ConnectionConfiguration.User, typedHandle.ConnectionConfiguration.Tickets, typedHandle.ConnectionConfiguration.TrustFile, explicitPath ?? typedHandle.DepotPath, (int)typedHandle.Changelist, 0 /* Since I have no history available */, false, out actualChangelist, out files, out dirs);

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

                    DateTime fileTime = DateTimeOffset.FromUnixTimeSeconds((long)file.FileChangeTime).UtcDateTime;
                    DateTime clTime = DateTimeOffset.FromUnixTimeSeconds((long)file.ChangelistTime).UtcDateTime;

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
                    var info = new DummyP4DirectoryInfo() { Name = dir.Name, LastWriteTime = /*file.FileChangeTime*/DateTime.UtcNow, CreationTime = DateTime.UtcNow };

                    tmpObjectInfos.Add(info);
                }
            }

            objectInfos = tmpObjectInfos.ToArray();

            return true;
        }

        private readonly object m_CachedStreamPathLock = new();
        private Dictionary<string, string?> m_StreamPathCache = new();

        private bool GetStreamPath(WorkspaceDirectoryHandle typedHandle, out string? streamPath)
        {
            lock (m_CachedStreamPathLock)
            {
                if (m_StreamPathCache.TryGetValue(typedHandle.WorkspaceName, out streamPath))
                {
                    return true;
                }
            }

            bool result = m_P4ContentApiService.GetWorkspaceStreamPath(typedHandle.ConnectionConfiguration.ServerAddress, typedHandle.ConnectionConfiguration.User, typedHandle.ConnectionConfiguration.Tickets, typedHandle.ConnectionConfiguration.TrustFile, typedHandle.WorkspaceName, out streamPath);

            if (result == false)
            {
                return false;
            }

            lock (m_CachedStreamPathLock)
            {
                m_StreamPathCache[typedHandle.WorkspaceName] = streamPath;
            }

            return true;
        }

        public bool EnumerateDirectory(WorkspaceDirectoryHandle typedHandle, out IP4FileSystemObjectInfo[] objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs)
        {
            if (GetStreamPath(typedHandle, out string? streamPath) == false)
            {
                files = null;
                dirs = null;
                objectInfos = Array.Empty<IP4FileSystemObjectInfo>();

                return false;
            }

            bool result = m_P4ContentApiService.GetWorkspaceNodeContent(typedHandle.ConnectionConfiguration.ServerAddress, typedHandle.ConnectionConfiguration.User, typedHandle.ConnectionConfiguration.Tickets, typedHandle.ConnectionConfiguration.TrustFile, typedHandle.WorkspaceName, streamPath, typedHandle.WorkspacePath, out files, out dirs);

            if (result == false)
            {
                objectInfos = Array.Empty<IP4FileSystemObjectInfo>();

                return false;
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

                    DateTime fileTime = DateTimeOffset.FromUnixTimeSeconds((long)file.FileChangeTime).UtcDateTime;
                    DateTime clTime = DateTimeOffset.FromUnixTimeSeconds((long)file.ChangelistTime).UtcDateTime;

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
                    var info = new DummyP4DirectoryInfo() { Name = dir.Name, LastWriteTime = /*file.FileChangeTime*/DateTime.UtcNow, CreationTime = DateTime.UtcNow };

                    tmpObjectInfos.Add(info);
                }
            }

            objectInfos = tmpObjectInfos.ToArray();

            return true;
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
