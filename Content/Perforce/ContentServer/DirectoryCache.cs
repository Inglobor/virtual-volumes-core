using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Reflection.Metadata;
using System.Text.Json;
using System.Threading;

using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer.Standard.Model.Storage.V1;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System;
using WW.VV.Common.Paths;
using System.Net.Http.Json;
using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.ContentServer.Standard;
using WW.VV.Content.Perforce.Api.Managed.Sources;

namespace WW.VV.Content.Perforce.ContentServer
{
    public class DirectoryCache : IDisposable, IDirectoryCache
    {
        /// <summary>
        /// Stores version history of directory nodes.
        /// </summary>
        private ContentNode m_DirectoryVersionRoot = new();

        /// <summary>
        /// Temp representation of sync store root. Eventually the server should use higher-level root since it should store more data types.
        /// </summary>
        private readonly string m_SyncStoreRoot;

        private readonly ILogger m_Logger;

        public DirectoryCache(string syncStoreRoot, ILogger logger, bool deserialize = true)
        {
            m_Logger = logger;
            m_SyncStoreRoot = syncStoreRoot;

            if (deserialize)
            {
                TryDeserialize();
            }
        }

        /// <summary>
        /// Tries to enumerate directory from cache metadata.
        /// </summary>
        public bool TryEnumerateDirectory(IP4ObjectHandle handle, string depotPath, uint revision, out IP4FileSystemObjectInfo[]? objectInfos)
        {
            lock (m_DirectoryVersionRoot)
            {
                objectInfos = null;

                List<string> segs = new();

                segs.Add(handle.ConnectionConfiguration.ServerAddress);

                if (depotPath != null)  // Can be null for shelve CS.. but this is ugly
                {
                    segs.AddRange(depotPath.Split('/', StringSplitOptions.RemoveEmptyEntries));
                }

                string[] segments = segs.ToArray();

                ContentNode? node = m_DirectoryVersionRoot.GetDeepestNodeByPath(segments, revision, out uint nodeDepth, out uint effectiveRevision);

                System.Diagnostics.Debug.Assert(nodeDepth <= segments.Length);

                if (node == null)
                {
                    // There's no such content to be enumerated
                    objectInfos = Array.Empty<IP4FileSystemObjectInfo>();

                    return false;
                }

                if (nodeDepth == segments.Length)
                {
                    // Content node for my target does exist. Ancestral nodes indicate the revision in question haven't changed since `effectiveRevision` (note that if `typedHandle.Revision` == `effectiveRevision` then I don't know whether they match since content nodes did not contain info or since content nodes say they are == -- information loss in method call).

                    // Ask the node for version information as of `effectiveRevision`
                    if (node.TryGetVersion(effectiveRevision, out NodeContentVersionRecord? version))
                    {
                        // TODO: Move the impl to the version record itself?
                        var tmpObjectInfos = new List<IP4FileSystemObjectInfo>();

                        if (version.Files != null)
                        {
                            foreach (var file in version.Files)
                            {
                                var info = new DummyP4FileInfo(file.TypeFlags, file.DepotPath.Substring(0, file.DepotPath.LastIndexOf('/'))) { Name = file.Name, Length = file.FileSize, LastWriteTime = file.LastWriteTime, ChangelistTime = file.ChangelistTime, Revision = file.Revision, Changelist = file.Changelist };

                                tmpObjectInfos.Add(info);
                            }
                        }

                        if (version.Directories != null)
                        {
                            foreach (var dir in version.Directories)
                            {
                                var info = new DummyP4DirectoryInfo() { Name = dir.Name, LastWriteTime = /*file.FileChangeTime*/DateTime.UtcNow, CreationTime = DateTime.UtcNow };

                                tmpObjectInfos.Add(info);
                            }
                        }

                        objectInfos = tmpObjectInfos.ToArray();

                        return true;
                    }

                    // Else the node does not contain info for given version
                }

                // Else node not found at all, let alone its history
                return false;
            }
        }

        public void UpdateDirectoryEnumerationInfo(IP4ObjectHandle handle, int actualChangelist, List<FileNodeEntry>? files, List<DirNodeEntry>? dirs, string? explicitPath = null)
        {
            lock (m_DirectoryVersionRoot)
            {

                // var typedHandle = (handle as DepotObjectHandle)!;

                List<string> segs = new();

                segs.Add(handle.ConnectionConfiguration.ServerAddress);

                if (handle is DepotObjectHandle depotObjectHandle)
                {
                    segs.AddRange(depotObjectHandle.DepotPath.Split('/', StringSplitOptions.RemoveEmptyEntries));

                    string[] segments = segs.ToArray();

                    m_DirectoryVersionRoot.Update(segments, 0, (uint)actualChangelist, depotObjectHandle.Changelist, files, dirs);
                }
                else if (handle is WorkspaceDirectoryHandle workspaceDirectoryHandle)
                {
                    segs.Add(workspaceDirectoryHandle.WorkspaceName);

                    if (workspaceDirectoryHandle.WorkspacePath != null)
                    {
                        segs.AddRange(workspaceDirectoryHandle.WorkspacePath.Split('/', StringSplitOptions.RemoveEmptyEntries));
                    }

                    string[] segments = segs.ToArray();

                    m_DirectoryVersionRoot.Update(segments, 0, 1, 1, files, dirs);
                }
                else
                {
                    return;
                }
            }
        }

        public bool TryGetFileLength(IP4ObjectHandle handle, out ulong fileLength, out bool queryNode, out bool queryFileSize)
        {
            lock (m_DirectoryVersionRoot)
            {

                queryNode = false;
                queryFileSize = false;
                fileLength = 0;

                var typedHandle = (handle as DepotObjectHandle)!;

                //string myPrefix = typedHandle.DepotPath.TrimEnd('/') + '/';
                List<string> segs = new();

                segs.Add(typedHandle.ConnectionConfiguration.ServerAddress);
                segs.AddRange(typedHandle.DepotPath.Split('/', StringSplitOptions.RemoveEmptyEntries));

                string[] segments = segs.ToArray();

                ContentNode? node = m_DirectoryVersionRoot.GetDeepestNodeByPath(segments.AsSpan(0, segments.Length - 1), typedHandle.Changelist, out uint nodeDepth, out uint effectiveChangelist);

                System.Diagnostics.Debug.Assert(nodeDepth <= segments.Length);

                if (node == null)
                {
                    // There's no such content to be enumerated

                    // TODO: Emit some warning
                    return false;
                }

                ulong fileRevision = 0;

                if (nodeDepth == segments.Length - 1)
                {
                    // Content node for my target does exist. Ancestral nodes indicate the revision in question haven't changed since `effectiveRevision` (note that if `typedHandle.Revision` == `effectiveRevision` then I don't know whether they match since content nodes did not contain info or since content nodes say they are == -- information loss in method call).

                    // Ask the node for version information as of `effectiveRevision`
                    if (node.TryGetVersion(effectiveChangelist, out NodeContentVersionRecord version))
                    {
                        FileSizeQueryResult sizeQueryResult = version.TryGetFileSize(segments.Last(), out fileLength, out fileRevision);

                        if (sizeQueryResult == FileSizeQueryResult.Success)
                        {
                            // All good, file size found
                            return true;
                        }
                        else if (sizeQueryResult == FileSizeQueryResult.NoSuchFile)
                        {
                            // No such file - client is querying bad data
                            // TODO: Emit some warning
                            fileLength = 0;

                            return false;
                        }
                        else
                        {
                            // File is there and I don't know its size
                            queryFileSize = true;
                        }
                    }
                    else
                    {
                        // Version info not found in node
                        queryNode = true;
                    }
                }
                else
                {
                    // No such node
                    queryNode = true;
                }

                // I surely didn't find the size so far, try sources I have at disposal

                return true;
            }
        }

        public bool UpdateFileLength(IContentServerRequestContext context, IP4ObjectHandle handle, ulong fileLength, int actualChangelist)
        {
            lock (m_DirectoryVersionRoot)
            {

                var typedHandle = (handle as DepotObjectHandle)!;

                //string myPrefix = typedHandle.DepotPath.TrimEnd('/') + '/';
                List<string> segs = new();

                segs.Add(typedHandle.ConnectionConfiguration.ServerAddress);
                segs.AddRange(typedHandle.DepotPath.Split('/', StringSplitOptions.RemoveEmptyEntries));

                string[] segments = segs.ToArray();

                // TODO: This should be async to this method call
                lock (m_DirectoryVersionRoot)
                {
                    m_DirectoryVersionRoot.UpdateFileSize(segments, 0, (uint)actualChangelist, fileLength);
                }

                return true;
            }
        }

        public bool TryGetContentKey(ConnectionConfiguration connectionConfiguration, string depotPath, uint changelist, out ContentKey? key, out bool queryNode, out bool queryFileKey)
        {
            lock (m_DirectoryVersionRoot)
            {

                key = null;

                queryNode = false;
                queryFileKey = false;

                List<string> segs = new();

                segs.Add(connectionConfiguration.ServerAddress);
                segs.AddRange(depotPath.Split('/', StringSplitOptions.RemoveEmptyEntries));

                string[] segments = segs.ToArray();

                ContentNode? node = m_DirectoryVersionRoot.GetDeepestNodeByPath(segments.AsSpan(0, segments.Length - 1), changelist, out uint nodeDepth, out uint effectiveChangelist);

                System.Diagnostics.Debug.Assert(nodeDepth <= segments.Length);

                if (node == null)
                {
                    // There's no such content to be enumerated

                    // TODO: Emit some warning
                    return false;
                }

                ContentKey? fileKey = null;

                if (nodeDepth == segments.Length - 1)
                {
                    // Content node for my target does exist. Ancestral nodes indicate the revision in question haven't changed since `effectiveRevision` (note that if `typedHandle.Revision` == `effectiveRevision` then I don't know whether they match since content nodes did not contain info or since content nodes say they are == -- information loss in method call).

                    // Ask the node for version information as of `effectiveRevision`
                    if (node.TryGetVersion(effectiveChangelist, out NodeContentVersionRecord version))
                    {
                        FileKeyQueryResult keyQueryResult = version.TryGetFileKey(segments.Last(), out fileKey);

                        if (keyQueryResult == FileKeyQueryResult.Success)
                        {
                            // All good, file size found
                            key = fileKey;

                            return true;
                        }
                        else if (keyQueryResult == FileKeyQueryResult.NoSuchFile)
                        {
                            // No such file - client is querying bad data
                            // TODO: Emit some warning

                            return false;
                        }
                        else
                        {
                            // File is there and I don't know its size
                            queryFileKey = true;
                        }
                    }
                    else
                    {
                        // Version info not found in node
                        queryNode = true;
                    }
                }
                else
                {
                    // No such node
                    queryNode = true;
                }

                return false;
            }
        }

        public void UpdateContentKey(ConnectionConfiguration connectionConfiguration, string depotPath, uint effectiveChangelist, ContentKey fileKey)
        {
            lock (m_DirectoryVersionRoot)
            {
                List<string> segs = new();

                segs.Add(connectionConfiguration.ServerAddress);
                segs.AddRange(depotPath.Split('/', StringSplitOptions.RemoveEmptyEntries));

                string[] segments = segs.ToArray();

                lock (m_DirectoryVersionRoot)
                {
                    m_DirectoryVersionRoot.UpdateFileKey(segments, 0, effectiveChangelist, fileKey.Path, fileKey.Rev);
                }
            }
        }

        private const int CurrentVersion = 1;

        public void Serialize()
        {
            string localPath = Path.Combine(m_SyncStoreRoot, "meta", CurrentVersion.ToString(), "store.mono.json");
            var descriptor = m_DirectoryVersionRoot.ToStorageDescriptor();

            Directory.CreateDirectory(Path.GetDirectoryName(localPath));

            using FileStream output = new FileStream(localPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);

            JsonSerializer.Serialize(output, descriptor, new JsonSerializerOptions() { WriteIndented = true });
        }

        public void TryDeserialize()
        {
            string localPath = Path.Combine(m_SyncStoreRoot, "meta", CurrentVersion.ToString(), "store.mono.json");

            if (File.Exists(localPath) == false)
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(localPath));

            using FileStream input = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            ContentNodeStorageDescriptor descriptor = JsonSerializer.Deserialize<ContentNodeStorageDescriptor>(input);

            m_DirectoryVersionRoot = ContentNode.FromDescriptor(descriptor);
        }

        private bool m_DisposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    Serialize();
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
