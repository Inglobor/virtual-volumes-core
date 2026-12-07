using Microsoft.Extensions.Logging;

using WW.VV.Common.Cache2;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;

namespace WW.VV.Content.Perforce.ContentServer
{
    /// <summary>
    /// Opaque token for content access.
    /// </summary>
    public interface IP4ObjectHandle
    {
        ConnectionConfiguration ConnectionConfiguration { get; }
        string Path { get; }
    }

    public interface IContentServerRequestContext
    {
    }

    public interface IContentServerRequestContextFactory
    {
        IContentServerRequestContext Create();
    }

    public interface IDepotFileWithKey
    {
        string DepotFile { get; }
        string LbrPath { get; }
        string LbrRev { get; }
    }

    public interface IWorkspaceFileWithKey: IDepotFileWithKey
    {
        uint Revision { get; }
    }


    /// <summary>
    /// Layer interface of a content server.
    /// </summary>
    // TODO This should probably exist in separate assembly to separate concerns here.
    public interface IContentServer: IDisposable
    {
        /// <summary>
        /// Provides handle to use for subsequent operations. 
        /// </summary>
        /// <remarks>
        /// The handle is intended to be opaque.
        /// </remarks>
        IP4ObjectHandle GetFileHandle(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision, uint changelist, bool isSubjectToLineEndTreatment = false);
        IP4ObjectHandle GetDirectoryHandle(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision, uint changelist, bool isSubjectToLineEndTreatment = false);
        IP4ObjectHandle GetDirectoryHandle(IContentServerRequestContext serverCtx, ConnectionConfiguration server, string workspaceName, string m_NodePrefix);
        IP4ObjectHandle GetStreamDirectoryHandle(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string streamPath, uint revision, uint changelist);

        // Enumerate directory
        // TODO More complex return value
        // TODO: More complex context!!!
        bool EnumerateDirectory(IContentServerRequestContext context, IP4ObjectHandle handle, out IP4FileSystemObjectInfo[] objectInfos);

        // Get file length
        bool GetFileLength(IContentServerRequestContext context, IP4ObjectHandle handle, out ulong fileLength, ulong fileSizeEstimate);

        // Get file content block
        bool GetFileContent(IContentServerRequestContext context, IP4ObjectHandle handle, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength, ulong fileSizeEstimate);

        // Provide streaming hint
        void HintContentAccess(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision);

        IContentServerRequestContextFactory GetRequestContextFactory();
        void WaitForPendingSourceConstructions();

        void OnBackgroundTasksTick();

#warning TODO: Dubious here? Yes -- both should be available from some sort of provider (service provider, why not).
        ILowLevelContentServer? LocalServer { get; }
        IUnbufferedDiskContentCache2? P4ImageCache { get; }
    }

    public interface IP4FileSystemObjectInfo
    {
        /// <summary>
        /// Name of the object.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Unique ID of the object, if known/available.
        /// </summary>
        uint? ID { get; }
    }

    public interface IP4FileInfo : IP4FileSystemObjectInfo
    {
        ulong? Length { get; }
        DateTime ChangelistTime { get; }
        DateTime LastWriteTime { get; }
        ulong Revision { get; }
        ulong Changelist { get; }

        bool IsDeleted { get;}

        /// <summary>
        /// If set, the size reported in general metadata query (e.g. fstat) may not be valid on client.
        /// </summary>
        /// <remarks>
        /// This revolves around binary vs. text (and other) file types, in particular around CRLF-adjusted or not ones.
        /// </remarks>
        FileTypeFlags TypeFlags { get; }

#warning TODO: Make use of this path
        string ParentDepotPath { get; }

        string? KeyPath { get; }
        string? KeyVersion { get; }
    }

    /// <summary>
    /// Represents logical folder in P4 depot space.
    /// </summary>
    public interface IP4DirectoryInfo : IP4FileSystemObjectInfo
    {
        string? ExplicitDepotPath { get; }
    }

    /// <summary>
    /// Represents contents of logical folder in P4 depot space at specific changelist.
    /// </summary>
    public interface IP4NodeInfo
    {
        /// <summary>
        /// First changelist the information is guaranteed to be valid for.
        /// </summary>
        ulong ValidSinceChangelist { get; }
    }

    public interface ITmpCsRequestContext
    {
        IObjectNameProvider ObjectNameProvider { get; }
    }

    /// <summary>
    /// Represents generic key for a file content within P4 server.
    /// </summary>
    public struct FileKey
    {
        public string Path { get; }
        public string Version { get; }

        public FileKey(string path, string version)
        {
            Path = path;
            Version = version;
        }
    }
    public struct WorkspaceFileKey
    {
        public string Path { get; }
        public string Version { get; }
        public uint Revision { get; }

        public WorkspaceFileKey(string path, string version, uint revision)
        {
            Path = path;
            Version = version;

            Revision = revision;
        }
    }

#warning TODO: The interface itself shall not be disposable!!!
    public interface IContentApi: IDisposable
    {
        // TODO: This should represent an API for a source so access props should not be per-call like below.
        bool GetTreeContent(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, out IDepotDirectoryNode4? node, CancellationToken cancellationToken);
        bool GetStreamContent(string server, string user, string? tickets, string? trustFile, string streamPath, int targetChangelist, out IDepotDirectoryNode4? node, CancellationToken cancellationToken);

        bool GetShelveContent(string server, string user, string? tickets, string? trustFile, int shelveNumber, string rootPath, out IDirNodeEntry3? node);

        bool GetTreeSizes(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, CancellationToken cancellationToken, out IDepotDirectoryNode4? node);
        bool GetStreamSizes(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, out IDepotDirectoryNode4? node, CancellationToken cancellationToken);

        bool GetFileKey(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, out FileKey key);
        bool GetNodeKeys(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, out IReadOnlyList<IDepotFileWithKey>? files);
        bool GetSubTreeKeys(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, out IReadOnlyList<IDepotFileWithKey>? files);
        bool GetWorkspaceContent(string server, string user, string? tickets, string? trustFile, string workspaceName, string? prefix, out IDepotDirectoryNode4? node, CancellationToken cancellationToken);
        bool GetWorkspaceSizes(string server, string user, string? tickets, string? trustFile, string workspaceName, string? prefix, out IDepotDirectoryNode4? node, CancellationToken cancellationToken);
        bool UpdateWorkspaceOnServer(ConnectionConfiguration accessConfiguration, string workspaceName, uint revision);

        bool PrintDepotFileToCallback(ConnectionConfiguration connectionConfig, string depotPath, ulong fileRevision, IWriteCallback writeCallback, ulong? offset = null, ulong? length = null, bool isShelve = false, bool verbose = false);
        bool PrintDepotFileToLocalPath(ConnectionConfiguration connectionConfig, string depotPath, ulong fileRevision, string printPath, ulong? fileLengthHint = null);

        bool GetDepotNodeContent(string server, string user, string? tickets, string? trustFile, string depotPath, int targetChangelist, int lastKnownChangelist, bool isStream, out int actualChangelist, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs);
        bool GetWorkspaceNodeContent(string server, string user, string? tickets, string? trustFile, string workspaceName, string? streamName, string workspacePath, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs);
        bool GetWorkspaceStreamPath(string server, string user, string? tickets, string? trustFile, string workspaceName, out string? streamPath);
    }

    [Flags]
    public enum SizeInfoType
    {
        Text,
        Binary,
    }

    [Flags]
    public enum FileTypeFlags : uint
    {
        Undefined = 0,
		Text = 1,
		Binary = 2,
		Symlink = 3,
		Apple = 4,
		Resource = 5,
		Unicode = 6,
		Utf16 = 7,
		Utf8 = 8,
        TypeMask = 0xf,

		LocalModTime = 0x10,
		Writeable = 0x20,
		Executable = 0x40,
		Exclusive = 0x80,
		ExpandRCSs = 0x100,
		LimitedExpandRCSs = 0x200,

		Compress = 0x400,
		Delta = 0x800,
		Full = 0x1000,
    }

    public static class FileTypeFlagsExtensions
    {
        public static bool IsTextual(this FileTypeFlags self)
        {
            FileTypeFlags type = (self & FileTypeFlags.TypeMask);

            return ((type == FileTypeFlags.Text) || (type == FileTypeFlags.Utf8) || (type == FileTypeFlags.Utf16));
        }
        public static bool IsWriteable(this FileTypeFlags self)
        {
            return ((self & FileTypeFlags.Writeable) != 0);
        }
        public static bool IsExecutable(this FileTypeFlags self)
        {
            return ((self & FileTypeFlags.Executable) != 0);
        }
    }

    public static class FlagHelper
    {
        public static SizeInfoType FullFileTypeToSizeInfoType(FileTypeFlags type)
        {
            if (((type & FileTypeFlags.Text) != 0) || ((type & FileTypeFlags.Utf8) != 0) || ((type & FileTypeFlags.Utf16) != 0))
            {
                return SizeInfoType.Text;
            }

            return SizeInfoType.Binary;
        }
    }

    public interface INodeEntry3Base
    {
        string? Name { get; }
        ReadOnlyMemory<char>? Name2 { get; }
    }

    public interface INodeEntryBase4
    {
        string? NameString { get; }
        ReadOnlyMemory<char>? Name { get; }
    }

    public interface IFileNodeEntry3 : INodeEntry3Base
    {
        string DepotPath { get; }
        ChangeType Change { get; }
        FileTypeFlags TypeFlags { get; }
        ulong FileSize { get; }
        ulong FileRevision { get; }
        ulong Changelist { get; }
        ulong ChangelistTime { get; }
        ulong FileChangeTime { get; }
    }

    public interface IFileNodeEntry4: IFileNodeEntry3, INodeEntryBase4
    {
    }

    public interface IWorkspaceFileNode : IFileNodeEntry3
    {
        ReadOnlyMemory<char> LogicalPath { get; }
    }

    public interface INodeEntry4Base
    {
        ReadOnlyMemory<char> Name { get; }
    }
}
