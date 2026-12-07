using Perforce.P4;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed.Sources;
using WW.VV.Content.Perforce.Common;
using P4 = Perforce.P4;

namespace WW.VV.Content.Perforce.ContentServer.Naive
{
    public class NaiveContentServer : ILowLevelContentServer
    {
        public NaiveContentServer()
        {
        }

        #warning Obsolete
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
            // How do I list P4 content:
            // - Dirs: `p4 dirs //a/b/*`
            // - Files: `p4 fstat -Olhp -Dl -F "^headAction=delete & ^headAction=move/delete" //a/b/c/d/*`
            //  - Note that this yields both files and directories, and provides the usual `fstat` content - file metadata

            // E.g.:
            //... depotFile //a/b/c/d/e.f
            //... headAction add
            //... headType text
            //... headTime 1668174791
            //... headRev 1
            //... headChange 10
            //... headModTime 1664403120
            //... fileSize 17
            //... digest 13C7258D15D0B85D0E50343F36E036DC

            //... dir //a/b/c/d/g

            var typedHandle = handle as DepotObjectHandle;

            ServerAddress address = new(typedHandle.ConnectionConfiguration.ServerAddress);
            Server server = new(address);

            using Repository repository = new(server);

            Connection connection = repository.Connection;

            connection.UserName = typedHandle.ConnectionConfiguration.User;
            connection.Connect(null);

            // TODO: This is wrong, does not take the revision # into account (API does not support that!)
            GetDepotDirsCmdOptions dirOpts = new(GetDepotDirsCmdFlags.None, null);
            string pathB = typedHandle.DepotPath.TrimEnd('/') + "/";
            string pathQ = pathB + "*";
            var dirNames = repository.GetDepotDirs(dirOpts, pathQ);

            GetDepotFilesCmdOptions fileOpts = new(GetDepotFilesCmdFlags.NotDeleted, int.MaxValue);
            FileSpec spec = new FileSpec(new DepotPath(pathQ), new ChangelistIdVersion((int)typedHandle.Revision));
            var fileInfos = repository.GetDepotFiles(new FileSpec[] { spec }, fileOpts);

            List<IP4FileSystemObjectInfo> infos = new();

            foreach (var dirName in dirNames)
            {
                infos.Add(new DummyP4DirectoryInfo() { Name = dirName.Substring(pathB.Length), LastWriteTime = DateTime.UtcNow, CreationTime = DateTime.UtcNow });
            }

            if (fileInfos != null)
            {
                foreach (var fileInfo in fileInfos)
                {
                    // Ignoring line end mangling
                    infos.Add(new DummyP4FileInfo(FileTypeFlags.Binary, fileInfo.DepotPath.Path.Substring(0, fileInfo.DepotPath.Path.LastIndexOf('/'))) { Name = fileInfo.DepotPath.Path.Substring(pathB.Length), Length = null, LastWriteTime = DateTime.UtcNow, ChangelistTime = DateTime.UtcNow, Revision = (uint)(fileInfo.Version as Revision).Rev });
                }
            }

            objectInfos = infos.ToArray();

            return true;
        }

        public bool GetFileContent(IContentServerRequestContext context, IP4ObjectHandle handle, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength, ulong fileSizeEstimate)
        {
            var typedHandle = handle as DepotObjectHandle;

            ServerAddress address = new(typedHandle.ConnectionConfiguration.ServerAddress);
            Server server = new(address);

            using Repository repository = new(server);

            Connection connection = repository.Connection;

            connection.UserName = typedHandle.ConnectionConfiguration.User;
            connection.Connect(null);

            // TODO: This is wrong, does not take the revision # into account (API does not support that!)
            string pathB = typedHandle.DepotPath;

            GetFileContentsCmdOptions fileOpts = new(GetFileContentsCmdFlags.None, null);
            FileSpec spec = new FileSpec(new DepotPath(pathB), new Revision((int)typedHandle.Revision));
            var fileInfos = repository.GetFileContentsEx(new FileSpec[] { spec }, fileOpts);

            var target = fileInfos?.Skip(1).FirstOrDefault();
            byte[] content = null;

            if (target is byte[] payload)
            {
                content = payload;
            }
            else if (target is string payload3)
            {
                MemoryStream ms = new();

                using StreamWriter w = new(ms);

                w.Write(payload3.ReplaceLineEndings());
                w.Flush();
                content = ms.ToArray();
            }
            else
            {
                content = new byte[0];
            }

            uint realStartOffset = Math.Min((uint)offset, (uint)content.Length);
            uint realReadLength = Math.Min(length, (uint)(content.Length - realStartOffset));

            bytesRead = realReadLength;
            Buffer.BlockCopy(content, (int)realStartOffset, buffer, 0, (int)bytesRead);

            return true;
        }

        public bool GetFileLength(IContentServerRequestContext context, IP4ObjectHandle handle, out ulong fileLength, ulong fileSizeEstimate)
        {
            var typedHandle = handle as DepotObjectHandle;

            ServerAddress address = new(typedHandle.ConnectionConfiguration.ServerAddress);
            Server server = new(address);

            using Repository repository = new(server);

            Connection connection = repository.Connection;

            connection.UserName = typedHandle.ConnectionConfiguration.User;
            connection.Connect(null);

            // TODO: This is wrong, does not take the revision # into account (API does not support that!)
            string pathB = typedHandle.DepotPath;

            GetFileContentsCmdOptions fileOpts = new(GetFileContentsCmdFlags.None, null);
            FileSpec spec = new FileSpec(new DepotPath(pathB), new Revision((int)typedHandle.Revision));
            var fileInfos = repository.GetFileContentsEx(new FileSpec[] { spec }, fileOpts);

            var target = fileInfos?.Skip(1).FirstOrDefault();

            if (target is byte[] payload)
            {
                fileLength = (ulong)payload.Length;
            }
            else if (target is string payload3)
            {
                using MemoryStream ms = new();

                using StreamWriter w = new(ms);

                w.Write(payload3.ReplaceLineEndings());
                w.Flush();
                fileLength = (ulong)ms.Position;
            }
            else
            {
                fileLength = 0;
            }

            return true;
        }

        public void HintContentAccess(IContentServerRequestContext context, ConnectionConfiguration server, string depotPath, uint revision)
        {
            throw new NotImplementedException();
        }


        public IContentServerRequestContextFactory GetRequestContextFactory()
        {
            return new ContextFactory01();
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
    }

    class Context01 : IContentServerRequestContext
    {
    }

    class ContextFactory01 : IContentServerRequestContextFactory
    {
        public IContentServerRequestContext Create()
        {
            return new Context01();
        }
    }
}