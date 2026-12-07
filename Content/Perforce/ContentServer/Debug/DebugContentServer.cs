using Microsoft.Extensions.Logging;

using System.Reflection.Metadata;
using System.Runtime.CompilerServices;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed.Sources;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer.Standard;

namespace WW.VV.Content.Perforce.ContentServer.Debug
{
    public class DebugContentServer : ILowLevelContentServer
    {
        public DebugContentServer()
        {
        }
        public DebugContentServer(string serverAndPort)
        {
            ServerAndPort = serverAndPort;
        }

        class Changeset
        {
            public uint Changelist { get; init; }
            public IEnumerable<DebugFile> Files { get; init; }

            public Changeset(uint changeset, IEnumerable<DebugFile> files)
            {
                Changelist = changeset;
                Files = files;
            }
        }

        private List<Changeset> m_Changesets = new();

        public string ServerAndPort { get; set; }

        class DummyObjectHandle : IP4ObjectHandle
        {
            public ConnectionConfiguration ConnectionConfiguration { get; init; }
            public string DepotPath { get; init; }
            public uint Revision { get; init; }

            public string Path => DepotPath;
        }

        public IP4ObjectHandle GetFileHandle(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision, uint changelist, bool isSubjectToLineEndTreatment = false)
        {
            return new DummyObjectHandle() { ConnectionConfiguration = connectionConfiguration, DepotPath = depotPath, Revision = revision };
        }
        public IP4ObjectHandle GetDirectoryHandle(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision, uint changelist, bool isSubjectToLineEndTreatment = false)
        {
            return new DummyObjectHandle() { ConnectionConfiguration = connectionConfiguration, DepotPath = depotPath, Revision = revision };
        }

        public bool EnumerateDirectory(IContentServerRequestContext context, IP4ObjectHandle handle, out IP4FileSystemObjectInfo[] objectInfos)
        {
            // Ignoring connection configuration here
            List<IP4FileSystemObjectInfo> infos = new();
            HashSet<string> knownPaths = new();

            var typedHandle = handle as DepotObjectHandle;
            string myPrefix = typedHandle.DepotPath.TrimEnd('/') + '/';

            foreach (var changeset in m_Changesets)
            {
                if (changeset.Changelist > typedHandle.Revision)
                {
                    continue;
                }

                foreach (var file in changeset.Files)
                {
                    if (file.Path.StartsWith(myPrefix, StringComparison.InvariantCultureIgnoreCase) == false)
                    {
                        continue;
                    }

                    string subPath = file.Path.Substring(myPrefix.Length);
                    int nextSlash = subPath.IndexOf('/');
                    string subName = nextSlash == -1 ? subPath : subPath.Substring(0, nextSlash);

                    if (knownPaths.Contains(subName))
                    {
                        continue;
                    }

                    knownPaths.Add(subName);

                    if (nextSlash == -1)
                    {
                        infos.Add(new DummyP4FileInfo(file.OnDemandSize ? FileTypeFlags.Text : FileTypeFlags.Binary, myPrefix.TrimEnd('/')) { Name = subName, Length = file.OnDemandSize ? null : file.Size, LastWriteTime = DateTime.UtcNow, ChangelistTime = DateTime.UtcNow, Revision = file.Revision });
                    }
                    else
                    {
                        infos.Add(new DummyP4DirectoryInfo() { Name = subName, LastWriteTime = DateTime.UtcNow, CreationTime = DateTime.UtcNow });
                    }
                }
            }

            objectInfos = infos.ToArray();

            return true;
        }

        public bool GetFileContent(IContentServerRequestContext context, IP4ObjectHandle handle, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength, ulong fileSizeEstimate)
        {
            // Find the content/file in question
            var typedHandle = handle as DepotObjectHandle;

            foreach (var changeset in m_Changesets)
            {
                if (changeset.Changelist > typedHandle.Revision)
                {
                    continue;
                }

                foreach (var file in changeset.Files)
                {
                    if (file.Path.Equals(typedHandle.DepotPath, StringComparison.InvariantCultureIgnoreCase) == false)
                    {
                        continue;
                    }

                    if (file.IsDeleted == true)
                    {
                        break;
                    }

                    ulong readEnd = Math.Min((ulong)file.Content.Length, offset + length);
                    uint effectiveReadLength = (uint)(readEnd >= offset ? readEnd - offset : 0);

                    Buffer.BlockCopy(file.Content, (int)offset, buffer, 0, (int)effectiveReadLength);

                    bytesRead = effectiveReadLength;

                    return true;
                }
            }

            bytesRead = 0;

            return true;
        }

        public bool GetFileLength(IContentServerRequestContext context, IP4ObjectHandle handle, out ulong fileLength, ulong fileSizeEstimate)
        {
            // Find the content/file in question
            var typedHandle = handle as DepotObjectHandle;

            foreach (var changeset in m_Changesets)
            {
                if (changeset.Changelist > typedHandle.Revision)
                {
                    continue;
                }

                foreach (var file in changeset.Files)
                {
                    if (file.Path.Equals(typedHandle.DepotPath, StringComparison.InvariantCultureIgnoreCase) == false)
                    {
                        continue;
                    }

                    if (file.IsDeleted == true)
                    {
                        break;
                    }

                    fileLength = file.Size;

                    return true;
                }
            }

            fileLength = 0;

            return false;
        }

        public void HintContentAccess(IContentServerRequestContext context, ConnectionConfiguration server, string depotPath, uint revision)
        {
            throw new NotImplementedException();
        }

        public void DefineContent(uint changeset, IEnumerable<DebugFile> files)
        {
            m_Changesets.Add(new Changeset(changeset, files));
            m_Changesets = m_Changesets.OrderByDescending(changeset => changeset.Changelist).ToList();

            // Do I need/want anything more?
        }

        public IContentServerRequestContextFactory GetRequestContextFactory()
        {
            return new DebugContentServerRequestContextFactory();
        }

        public void OnBackgroundTasksTick()
        {
        }

        public void Dispose()
        {
        }

        public void TryDeserialize()
        {
        }

        public void Serialize()
        {
        }

        public void WaitForPendingSourceConstructions()
        {
        }

        internal bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, out IP4FileInfo? node)
        {
            node = null;

            foreach (var changeset in m_Changesets)
            {
                if (changeset.Changelist > changelist)
                {
                    continue;
                }

                foreach (var file in changeset.Files)
                {
                    if (file.Path.Equals(depotPath, StringComparison.InvariantCultureIgnoreCase) == false)
                    {
                        continue;
                    }

                    node = new DummyP4FileInfo(file.OnDemandSize ? FileTypeFlags.Text : FileTypeFlags.Binary, depotPath[..depotPath.LastIndexOf('/')]) { Name = depotPath[(depotPath.LastIndexOf('/') + 1)..], Length = file.OnDemandSize ? null : file.Size, LastWriteTime = DateTime.UtcNow, ChangelistTime = DateTime.UtcNow, Revision = file.Revision };

                    return true;
                }
            }

            return false;
        }

        internal class DebugCSNodeInfo : IP4NodeInfo
        {
            public ulong ValidSinceChangelist { get; init; }
            public List<IP4FileSystemObjectInfo> Objects { get; init; }

            public void CollectObjects(List<IP4FileSystemObjectInfo> objects, string? sourceRoot, ILogger logger)
            {
                objects.AddRange(Objects);
            }
        }

        internal bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, out DebugCSNodeInfo? node)
        {
            // Ignoring connection configuration here
            List<IP4FileSystemObjectInfo> infos = new();
            HashSet<string> knownPaths = new();

            string localDepotPath = depotPath.TrimEnd('/') + "/";

            foreach (var changeset in m_Changesets)
            {
                if (changeset.Changelist > changelist)
                {
                    continue;
                }

                foreach (var file in changeset.Files)
                {
                    if (file.Path.StartsWith(localDepotPath, StringComparison.InvariantCultureIgnoreCase) == false)
                    {
                        continue;
                    }

                    string subPath = file.Path.Substring(localDepotPath.Length);
                    int nextSlash = subPath.IndexOf('/');
                    string subName = nextSlash == -1 ? subPath : subPath.Substring(0, nextSlash);

                    if (knownPaths.Contains(subName))
                    {
                        continue;
                    }

                    knownPaths.Add(subName);

                    if (nextSlash == -1)
                    {
                        infos.Add(new DummyP4FileInfo(file.OnDemandSize ? FileTypeFlags.Text : FileTypeFlags.Binary, depotPath) { Name = subName, Length = file.OnDemandSize ? null : file.Size, LastWriteTime = DateTime.UtcNow, ChangelistTime = DateTime.UtcNow, Revision = file.Revision });
                    }
                    else
                    {
                        infos.Add(new DummyP4DirectoryInfo() { Name = subName, LastWriteTime = DateTime.UtcNow, CreationTime = DateTime.UtcNow });
                    }
                }
            }

            node = new DebugCSNodeInfo() { Objects = infos, ValidSinceChangelist = changelist };

            return true;
        }

        public IContentSource GetDebugSource()
        {
            return new DebugContentSource(this, ServerAndPort);
        }
    }
}