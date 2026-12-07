using Microsoft.Win32.SafeHandles;
using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Reflection.Metadata;
using System.Text.Json;
using System.Threading;

using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Common.OpSync.Generic2;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System;
using WW.VV.Common.Paths;
using WW.VV.Common.Cache2;
using Perforce.P4;
using WW.VV.Content.Perforce.ContentServer.Standard;
using WW.VV.Content.Perforce.ContentServer.Sources;
using WW.VV.Common.Components;

namespace WW.VV.Content.Perforce.ContentServer
{
    public partial class VolumeContext : IContentServer, IDisposable, IVolumeContext
    {
        /// <summary>
        /// Stores version history of directory nodes.
        /// </summary>
        // Optional local metadata cache
        private IDirectoryCache? m_LocalMetaDataCache;

        private readonly ServerApi m_ServerApiService;

        private readonly ILogger m_Logger;

        private readonly IObjectNameProvider m_ObjectNameBuilder;

        private readonly ILowLevelContentServer? m_LocalServer;

        public ILowLevelContentServer? LocalServer => m_LocalServer;

        public IUnbufferedDiskContentCache2? P4ImageCache => m_ContentSourceFactory?.P4ImageCache;

        private bool m_ContentServerIsPrivate;

        public VolumeContext(ILogger logger, IObjectNameProvider objectNameBuilder, ILowLevelContentServer? server, IContentSourceBuilder contentSourceFactory, ServerApi p4Api, IDirectoryCache? directoryCache = null, Settings? settings = null, bool contentServerIsPrivate = false)
        {
            m_Logger = logger;
            m_ServerApiService = p4Api;

            m_ObjectNameBuilder = objectNameBuilder;
            m_ContentSourceFactory = contentSourceFactory;

            m_LocalServer = server;
            m_ContentServerIsPrivate = contentServerIsPrivate;
            m_LocalMetaDataCache = directoryCache as DirectoryCache;
        }

        struct DummyTmpContext : ITmpCsRequestContext
        {
            public IObjectNameProvider ObjectNameProvider { get; set; }
        }

        public bool EnumerateDirectory(IContentServerRequestContext context, IP4ObjectHandle handle, out IP4FileSystemObjectInfo[] objectInfos)
        {
            bool result = EnumerateDirectoryInternal(context, handle, out objectInfos);

            if (result == false)
            {
                m_Logger.LogWarning("EnumerateDirectory: enumeration of '{Path}' failed", handle.Path);
            }
            else
            {
                m_Logger.LogTrace("EnumerateDirectory: '{Path}' enumerated, {Count} entries", handle.Path, objectInfos?.Length ?? 0);
            }

            return result;
        }
        private bool EnumerateDirectoryInternal(IContentServerRequestContext context, IP4ObjectHandle handle, out IP4FileSystemObjectInfo[] objectInfos)
        {
            objectInfos = null;

            DummyTmpContext dummyContext = new() { ObjectNameProvider = m_ObjectNameBuilder };

            if (handle is DepotObjectHandle depotObjectHandle)
            {
                return EnumerateDepotDirectory(handle, ref objectInfos, dummyContext, depotObjectHandle);
            }
            else if (handle is WorkspaceDirectoryHandle workspaceDirectoryHandle)
            {
                return EnumerateWorkspaceDirectory(workspaceDirectoryHandle, ref objectInfos, dummyContext);
            }

            return false;
        }

        private bool EnumerateWorkspaceDirectory(WorkspaceDirectoryHandle handle, ref IP4FileSystemObjectInfo[] objectInfos, DummyTmpContext dummyContext)
        {
            IP4FileSystemObjectInfo[]? cachedObjectInfos = null;

            // TODO: Maybe do this _after_ asking in sources as those are more targeted?
            // Using dummy fixed revision for the query
            bool found = m_LocalMetaDataCache?.TryEnumerateDirectory(handle, handle.WorkspacePath ?? string.Empty, 1, out cachedObjectInfos) ?? false;

            if (found)
            {
                objectInfos = cachedObjectInfos;

                return true;
            }

            // Node not found at all, let alone its history
            // Query the history of the node from content sources, if any
            var sources = Sources;

            if (sources.Any())
            {
                foreach (var source in sources)
                {
                    if ((source.Capabilities & ContentSourceCapabilities.StructuralInformation) == 0)
                    {
                        continue;
                    }

                    if (source.ServerAndPort != handle.ConnectionConfiguration.ServerAddress)
                    {
                        continue;
                    }

                    IStructuralContentSource? typedSource = source as IStructuralContentSource;

                    System.Diagnostics.Debug.Assert(typedSource != null);

                    var tmpObjectInfos = new List<IP4FileSystemObjectInfo>();

                    // Using "1" as the universal revision - workspace content only has "one".
                    if (typedSource.GetNode(dummyContext, handle.WorkspacePath ?? string.Empty, 1, m_Logger, tmpObjectInfos) == false)
                    {
                        continue;
                    }

                    objectInfos = tmpObjectInfos.ToArray();

                    return true;
                }

                // throw new NotImplementedException("TODO: Implement source handling!");
            }

            // Query the history of the node from server, maybe it does exist
            var remoteSources = RemoteSources;

            foreach (var source in remoteSources)
            {
                if ((source.Capabilities & ContentSourceCapabilities.StructuralInformation) == 0)
                {
                    continue;
                }

                //bool result = source.EnumerateDirectory(handle, null, out objectInfos, out List<FileNodeEntry>? files, out List<DirNodeEntry>? dirs, out int actualChangelist);
                bool result = source.EnumerateDirectory(handle, out objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs);

                if (result == false)
                {
                    continue;
                }

                // Add the information to the cache
                m_LocalMetaDataCache?.UpdateDirectoryEnumerationInfo(handle, 1, files?.Select(e => e as FileNodeEntry).ToList(), dirs);

                return true;
            }

            return false;
        }

        private bool EnumerateDepotDirectory(IP4ObjectHandle handle, ref IP4FileSystemObjectInfo[] objectInfos, DummyTmpContext dummyContext, DepotObjectHandle typedHandle)
        {
            IP4FileSystemObjectInfo[]? cachedObjectInfos = null;

            // TODO: Maybe do this _after_ asking in sources as those are more targeted?
            bool found = m_LocalMetaDataCache?.TryEnumerateDirectory(handle, typedHandle.DepotPath, typedHandle.Revision, out cachedObjectInfos) ?? false;

            if (found)
            {
                objectInfos = cachedObjectInfos;

                return true;
            }

            // Node not found at all, let alone its history
            // Query the history of the node from content sources, if any
            var sources = Sources;

            if (sources.Any())
            {
                foreach (var source in sources)
                {
                    if ((source.Capabilities & ContentSourceCapabilities.StructuralInformation) == 0)
                    {
                        continue;
                    }

                    if (source.ServerAndPort != typedHandle.ConnectionConfiguration.ServerAddress)
                    {
                        continue;
                    }

                    IStructuralContentSource? typedSource = source as IStructuralContentSource;

                    System.Diagnostics.Debug.Assert(typedSource != null);

                    var tmpObjectInfos = new List<IP4FileSystemObjectInfo>();

                    if (typedSource.GetNode(dummyContext, typedHandle.DepotPath ?? String.Empty, typedHandle.Revision, m_Logger, tmpObjectInfos) == false)
                    {
                        continue;
                    }

                    objectInfos = tmpObjectInfos.ToArray();

                    return true;
                }

                // throw new NotImplementedException("TODO: Implement source handling!");
            }

            // Query the history of the node from server, maybe it does exist
            var remoteSources = RemoteSources;

            foreach (var source in remoteSources)
            {
                if ((source.Capabilities & ContentSourceCapabilities.StructuralInformation) == 0)
                {
                    continue;
                }

                bool result = source.EnumerateDirectory(typedHandle, null, out objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs, out int actualChangelist);

                if (result == false)
                {
                    continue;
                }

                // Add the information to the cache
                if (actualChangelist < 0)
                {
                    actualChangelist = 0;
                    m_Logger.LogWarning("Server returned invalid content revision for '{DepotPath}' as of revision '{Revision}'", typedHandle.DepotPath, typedHandle.Revision);
                }

                m_LocalMetaDataCache?.UpdateDirectoryEnumerationInfo(handle, actualChangelist, files?.Select(e => e as FileNodeEntry).ToList(), dirs);

                return true;
            }

            return false;
        }

        public static ulong? GetPlatformFileSize(FileNodeEntry file)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                return file.TypeFlags == FileTypeFlags.Text ? null : file.FileSize;
            }
            else
            {
                // TODO: It's not this simple, cases such as UTF file type _may_ add BOM on top of regular size.
                //return file.FileSize;
                return file.TypeFlags == FileTypeFlags.Text ? null : file.FileSize;
            }
        }
        public static ulong? GetPlatformFileSize(NamedFileNodeEntry file)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                return file.TypeFlags == FileTypeFlags.Text ? null : file.FileSize;
            }
            else
            {
                // TODO: It's not this simple, cases such as UTF file type _may_ add BOM on top of regular size.
                //return file.FileSize;
                return file.TypeFlags == FileTypeFlags.Text ? null : file.FileSize;
            }
        }

        public bool GetFileContent(IContentServerRequestContext context, IP4ObjectHandle handle, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength, ulong fileSizeEstimate)
        {
            var typedHandle = (handle as DepotObjectHandle)!;

            if (typedHandle.ContentKey == null)
            {
                typedHandle.ContentKey = GetContentKey(typedHandle.ConnectionConfiguration, typedHandle.DepotPath, typedHandle.Revision, typedHandle.Changelist);
            }

            return m_LocalServer.GetFileContent(context, handle, buffer, offset, length, out bytesRead, minimalExpectedLength, fileSizeEstimate);
        }

        public bool GetFileLength(IContentServerRequestContext context, IP4ObjectHandle handle, out ulong fileLength, ulong fileSizeEstimate)
        {
            var typedHandle = (handle as DepotObjectHandle)!;
            DummyTmpContext dummyContext = new() { ObjectNameProvider = m_ObjectNameBuilder };

            //string myPrefix = typedHandle.DepotPath.TrimEnd('/') + '/';
            List<string> segs = new();

            segs.Add(typedHandle.ConnectionConfiguration.ServerAddress);
            segs.AddRange(typedHandle.DepotPath.Split('/', StringSplitOptions.RemoveEmptyEntries));

            string[] segments = segs.ToArray();

            // TODO: Maybe do this _after_ asking in sources as those are more targeted?
            ulong cachedLength = 0;
            bool queryNode = false;
            bool queryFileSize = false;

            bool found1 = m_LocalMetaDataCache?.TryGetFileLength(handle, out cachedLength, out queryNode, out queryFileSize) ?? false;

            if (found1 && (queryNode == false) && (queryFileSize == false))
            {
                fileLength = cachedLength;

                return true;
            }

            // I surely didn't find the size so far, try sources I have at disposal
            var sources = Sources;

            if (sources.Any())
            {
                foreach (var source in sources)
                {
                    if ((source.Capabilities & ContentSourceCapabilities.FileSizeInformation) == 0)
                    {
                        continue;
                    }

                    if (source.ServerAndPort != typedHandle.ConnectionConfiguration.ServerAddress)
                    {
                        continue;
                    }

                    IFileInfoContentSource? typedSource = source as IFileInfoContentSource;

                    System.Diagnostics.Debug.Assert(typedSource != null);

                    if (typedSource.GetNode(dummyContext, typedHandle.DepotPath, typedHandle.Revision, m_Logger, out IP4FileInfo? fileInfo) == false)
                    {
                        m_Logger.LogError("Failed to find path `{Path}` in content source `{Source}`", typedHandle.DepotPath, typedSource.GetType().FullName);

                        continue;
                    }

                    if (fileInfo.Length.HasValue == false)
                    {
                        // TODO: Shouldn't it be _assured_ the length is in when using "file length" source?
                        m_Logger.LogCritical("File size information is missing from path `{Path}` in content source `{Source}`", typedHandle.DepotPath, typedSource.GetType().FullName);

                        continue;
                    }

                    fileLength = fileInfo.Length.Value;

                    return true;
                }
            }

            var remoteSources = RemoteSources;

            // Note for future: if I _had_ a way to query the size (e.g. to Proxy)...
            //foreach (var source in remoteSources)
            //{
            //    if ((source.Capabilities & ContentSourceCapabilities.FileSizeInformation) == 0)
            //    {
            //        continue;
            //    }

            //    if (source.ServerAndPort != typedHandle.ConnectionConfiguration.ServerAddress)
            //    {
            //        continue;
            //    }

            //    if (source.GetNode(dummyContext, typedHandle.DepotPath, typedHandle.Revision, out IP4FileInfo sourceNodeInfo) == false)
            //    {
            //        continue;
            //    }

            //    fileLength = sourceNodeInfo.Length.Value;

            //    return true;
            //}

            ulong fileRevision;
            ulong effectiveChangelist = 0;
            bool updateNode = false;

            if (queryNode)
            {
                // TODO: I should try sources again now as well, as they can contain the structure but not the size!

                bool found = false;

                foreach (var source in remoteSources)
                {
                    if ((source.Capabilities & ContentSourceCapabilities.StructuralInformation) == 0)
                    {
                        continue;
                    }

                    // Node not found at all -> go ahead and query the history of the node from server
                    // TODO: The int cast here, why is the type below 'int'?
#warning TODO: This should not be done when the info was obtained from source - in such case I should just re-query the source if necessary? Or better rely on the fact caller supplies file revision and not CL here -> no need to query anything and just cache the size using that revision #!

                    string dirPath = $"//{string.Join("/", segments.AsSpan(1, segments.Length - 2).ToArray())}";
                    bool result = source.EnumerateDirectory(typedHandle, dirPath, out var objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs, out int actualChangelist);

                    if (result == false)
                    {
                            // TODO: Trace failure?
                        continue;
                    }

                    // Add the information to the cache
                    m_LocalMetaDataCache?.UpdateDirectoryEnumerationInfo(handle, actualChangelist, files?.Select(e => e as FileNodeEntry).ToList(), dirs, dirPath);

                    // Re-query the information?
                    var fileEntry = files?.FirstOrDefault(file => Path.GetFileName(file.DepotPath) == segments.Last());

                    if (fileEntry == null)
                    {
                        // No such file - client is querying bad data
                        // TODO: Emit some warning
                        fileLength = 0;

                        return false;
                    }

                    if (fileEntry.TypeFlags == FileTypeFlags.Binary)
                    {
                        // All good, file size is known
                        fileLength = fileEntry.FileSize;

                        return true;
                    }

                    // Need to query the size
                    queryFileSize = true;
                    effectiveChangelist = (ulong) actualChangelist;
                    fileRevision = fileEntry.FileRevision;

                    found = true;
                    updateNode = true;
                    break;
                }

                if (found == false)
                {
                    // TODO: Emit error
                    fileLength = 0;

                    updateNode = false;
                }
            }

            // Debug.Assert(queryFileSize);

            // The only way I can query the server API is by printing the file
            {
                var requestContext = context as StandardContentServerRequestContext;

                if (requestContext == null)
                {
                    throw new InvalidOperationException("Unexpected context type supplied");
                }

                if (typedHandle.ContentKey == null)
                {
                    typedHandle.ContentKey = GetContentKey(typedHandle.ConnectionConfiguration, typedHandle.DepotPath, typedHandle.Revision, typedHandle.Changelist);
                }

                bool result = m_LocalServer.GetFileLength(context, handle, out ulong fileLength00, fileSizeEstimate);

                if (result == false)
                {
                    fileLength = 0;

                    return false;
                }

                fileLength = fileLength00;
            }

            // TODO: This should be async to this method call
            if (updateNode)
            {
                m_LocalMetaDataCache?.UpdateFileLength(context, handle, fileLength, (int) effectiveChangelist);
            }

            return true;
        }

        public ContentKey? GetContentKey(ConnectionConfiguration connectionConfiguration, string depotPath, uint revision, uint changelist)
        {
            DummyTmpContext dummyContext = new() { ObjectNameProvider = m_ObjectNameBuilder };

            ContentKey? fileKey = null;
            bool queryNode = false;
            bool queryFileKey = false;

            // TODO: Maybe do this _after_ asking in sources as those are more targeted?
            bool found1 = m_LocalMetaDataCache?.TryGetContentKey(connectionConfiguration, depotPath, changelist, out fileKey, out queryNode, out queryFileKey) ?? false;

            if (found1)
            {
                return fileKey;
            }

            // I surely didn't find the size so far, try sources I have at disposal
            var sources = Sources;

            if (sources.Any())
            {
                foreach (var source in sources)
                {
                    if ((source.Capabilities & ContentSourceCapabilities.ContentKeys) == 0)
                    {
                        continue;
                    }

                    if (source.ServerAndPort != connectionConfiguration.ServerAddress)
                    {
                        continue;
                    }

                    IFileInfoContentSource? typedSource = source as IFileInfoContentSource;

                    System.Diagnostics.Debug.Assert(typedSource != null);

                    if (typedSource.GetNode(dummyContext, depotPath, revision, m_Logger, out IP4FileInfo? sourceNodeInfo) == false)
                    {
                        continue;
                    }

                    if (sourceNodeInfo is IP4FileInfo fileInfo)
                    {
                        if (fileInfo.KeyVersion != null && fileInfo.KeyPath != null)
                        {
                            return new() { Path = fileInfo.KeyPath, Rev = fileInfo.KeyVersion };
                        }
                    }
                }
            }

            if (queryNode)
            {
                bool found = false;
                var remoteSources = RemoteSources;

                foreach (var source in remoteSources)
                {
                    if ((source.Capabilities & ContentSourceCapabilities.StructuralInformation) == 0)
                    {
                        continue;
                    }

                    // Node not found at all -> go ahead and query the history of the node from server
                    // TODO: The int cast here, why is the type below 'int'?
#warning TODO: This should not be done when the info was obtained from source - in such case I should just re-query the source if necessary? Or better rely on the fact caller supplies file revision and not CL here -> no need to query anything and just cache the size using that revision #!
                    DepotObjectHandle handle = new() { ConnectionConfiguration = connectionConfiguration, DepotPath = depotPath, Changelist = changelist, Revision = revision, IsFile = true };
                    string dirPath = depotPath.Substring(0, depotPath.LastIndexOf('/'));
                    bool result = source.EnumerateDirectory(handle, dirPath, out var objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs, out int actualChangelist);

                    if (result == false)
                    {
                        // TODO: Trace failure?
                        continue;
                    }

                    // Add the information to the cache
                    m_LocalMetaDataCache?.UpdateDirectoryEnumerationInfo(handle, actualChangelist, files?.Select(e => e as FileNodeEntry).ToList(), dirs, dirPath);

                    // Got query outcome, I'm good to ask for the key too
                    queryFileKey = true;

                    break;
                }

                // m_Logger.LogError("Querying node when accessing content key for '{Path}': not supported", depotPath);
            }

            if (queryFileKey)
            {
                // Node not found at all or not covering relevant information -> query from server
                var remoteSources = RemoteSources;

                foreach (var source in remoteSources)
                {
                    if ((source.Capabilities & ContentSourceCapabilities.ContentKeys) == 0)
                    {
                        continue;
                    }

                    ContentKey? key = source.GetKey(depotPath, revision, changelist);

                    if (key == null)
                    {
                        // TODO: Log issue

                        continue;
                    }

                    // Add the information to the cache
                    // TODO: This should be async to this method call
                    m_LocalMetaDataCache?.UpdateContentKey(connectionConfiguration, depotPath, changelist, key);

                    return key;
                }

                // TODO: Emit error
            }

            return null;
        }

        public IP4ObjectHandle GetFileHandle(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision, uint changelist, bool isSubjectToLineEndTreatment)
        {
#warning TODO: I should not be looking for the content key here necessarily - should be done when accessing content or opportunistically when querying other store data
            return new DepotObjectHandle() { ConnectionConfiguration = connectionConfiguration, DepotPath = depotPath, Revision = revision, Changelist = changelist, IsSubjectToLineEndTreatment = isSubjectToLineEndTreatment, IsFile = true /*, ContentKey = GetContentKey(connectionConfiguration, depotPath, revision, changelist)*/ };
        }

        public IP4ObjectHandle GetDirectoryHandle(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision, uint changelist, bool isSubjectToLineEndTreatment)
        {
            return new DepotObjectHandle() { ConnectionConfiguration = connectionConfiguration, DepotPath = depotPath, Revision = revision, Changelist = changelist, IsSubjectToLineEndTreatment = isSubjectToLineEndTreatment };
        }
        public IP4ObjectHandle GetDirectoryHandle(IContentServerRequestContext serverCtx, ConnectionConfiguration connectionConfiguration, string workspaceName, string workspacePath)
        {
            return new WorkspaceDirectoryHandle() { ConnectionConfiguration = connectionConfiguration, WorkspaceName = workspaceName, WorkspacePath = workspacePath };
        }

        public IP4ObjectHandle GetStreamDirectoryHandle(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string streamPath, uint revision, uint changelist)
        {
            return new DepotObjectHandle() { ConnectionConfiguration = connectionConfiguration, DepotPath = streamPath, Revision = revision, Changelist = changelist, IsSubjectToLineEndTreatment = false, IsStream = true };
        }

        public void HintContentAccess(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision)
        {
            throw new NotImplementedException();
        }

        public IContentServerRequestContextFactory GetRequestContextFactory()
        {
            return new StandardContentServerRequestContextFactory();
        }

        private bool m_DisposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    m_CancellationTokenSource.Cancel();
                    m_CancellationTokenSource.Dispose();

                    WaitForPendingSourceConstructions();

                    foreach (var source in m_Sources)
                    {
                        // source.Di
                    }

                    m_Sources.Clear();

                    foreach (var source in m_RemoteSources)
                    {
                        source.Dispose();
                    }

                    m_RemoteSources.Clear();

                    m_LocalMetaDataCache?.Dispose();
                    m_LocalMetaDataCache = null;

                    if (m_ContentServerIsPrivate)
                    {
                        m_LocalServer?.Dispose();
                    }
                }

                m_DisposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        private DummyTmpContext GetLocalContext()
        {
            return new DummyTmpContext() { ObjectNameProvider = m_ObjectNameBuilder };
        }

        internal void NotifyNetworkIoError(FileAccessContextBase context)
        {
            m_Logger.LogError("Network IO error reported by file access context");

            // TODO: Notify owner/emit event here
        }

        internal void NotifyLocalIoError(FileAccessContextBase context)
        {
            m_Logger.LogError("Local IO error reported by file access context");

            // TODO: Notify owner/emit event here
        }

        public void OnBackgroundTasksTick()
        {
#warning TODO: This needs to be cleaned up, should not be done from here!!!
            // m_LocalServer.OnBackgroundTasksTick();
        }

        private string m_DbgPurposeTag = string.Empty;

        public void DbgSetPurpose(string tag)
        {
            m_DbgPurposeTag = tag;
        }
    }

    public class VolumeContextComponent : IVolumeComponent
    {
        private VolumeContext m_VolumeContext;
        public string Token { get; init; }

        public IVolumeContext VolumeContext => m_VolumeContext;

        public VolumeContextComponent(VolumeContext volumeContext, string token)
        {
            m_VolumeContext = volumeContext;
            Token = token;
        }

        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    m_VolumeContext.Dispose();
                }

                disposedValue = true;
            }
        }
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        public void UpdateContext(VolumeContext updated)
        {
            var original = m_VolumeContext;

            m_VolumeContext = updated;
            original.Dispose();
        }
    }
}
