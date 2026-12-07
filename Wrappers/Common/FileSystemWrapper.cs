using System.Diagnostics.CodeAnalysis;

namespace WW.VV.Wrappers.Common
{
    /// <summary>
    /// Represents file system capable of performing handle-based IO.
    /// </summary>
    public interface IFileSystemWrapper : IDisposable
    {
        IHandle? CreateDirectory(string path, out ErrorCode errorCode);
        IHandle? OpenDirectory(string path, out ErrorCode errorCode);

        IHandle? CreateFile(string path, DesiredAccess access, DesiredShare share, CreationDisposition disposition, CreationOptions options, out ErrorCode errorCode);

        /// <summary>
        /// Root directory of the file system within hosting environment (e.g. "d:\myvolume").
        /// </summary>
        string Root { get; }
        string ID { get; }

        object? Tag { get; }

        object? Inner { get; }

        bool SetAttributes(string path, FileAttributes attributes, out ErrorCode result);
        bool GetAttributes(string path, out FileAttributes attributes, out ErrorCode result);
        bool DeleteFile(string path, out ErrorCode result);
        bool DeleteDirectory(string path, out ErrorCode result);
        void Restart();
        bool MoveFile(string path, string newPath, bool replaceIfExists, out ErrorCode errorCode);

        delegate void WrapperFailureDelegate(string message);

        event WrapperFailureDelegate WrapperFailure;

        bool ExtendedAttributesSupported { get; }

        bool SetAttributesRequiresWrite => true;
    }

    public interface IHandle : IDisposable
    {
        bool Write(byte[] payload, uint length, out uint bytesWritten, out ErrorCode result);

        /// <summary>
        /// Regular read API.
        /// </summary>
        bool Read(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result);
        /// <summary>
        /// Low-level read API ~ corresponding to "NtReadFile".
        /// </summary>
        bool ReadLowLevel(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result);
        bool Seek(int offset, MoveMethod method, out ErrorCode result);

        /// <summary>
        /// Provides time information for target. Note that the method does not grant specific DateTime kind.
        /// </summary>
        bool GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out ErrorCode result);
        bool SetAttributes(FileAttributes attributes, out ErrorCode result);
        bool GetAttributes(out FileAttributes attributes, out ErrorCode result);
        bool GetFileLength(out ulong length, out ErrorCode result);
        bool SetFileLength(ulong length, out ErrorCode result);

        bool GetID(out ulong id, out ErrorCode result);

        bool SetDeleteFlag(bool set, out ErrorCode result);
        bool SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, out ErrorCode result);

        IEnumerable<IObjectEnumInfo>? EnumerateObjects(out ErrorCode errorCode);
        IObjectEnumInfo? EnumerateObject(string name, out ErrorCode result);

        void ConfigureNoCleanup();

        bool GetExtendedAttributeNames([NotNullWhen(true)] out IEnumerable<string>? names, out ErrorCode result);
        bool GetExtendedAttributeValue(string name, [NotNullWhen(true)] out byte[]? value, out ErrorCode result);
        bool SetExtendedAttributeValue(string name, byte[] value, bool requireNew, bool requireExisting, out ErrorCode result);
        bool RemoveExtendedAttributeValue(string name, out ErrorCode result);
    }

    public enum MoveMethod
    {
        FILE_BEGIN = 0,
        FILE_CURRENT = 1,
        FILE_END = 2,
    }

    public enum ErrorCode
    {
        Success = 0,
        InvalidFunction = 1,
        FileNotFound = 2,
        PathNotFound = 3,
        AccessDenied = 5,
        InvalidHandle = 6,
        SharingViolation = 32,
        HandleEof = 38,
        NotSupported = 50,
        FileExists = 80,
        InvalidParameter = 87,
        DirectoryNotEmpty = 145,
        AlreadyExists = 183,

        /// <summary>
        /// Directory name is invalid. Original is "Error_Directory".
        /// </summary>
        Directory = 267,
    }

    public enum CreationDisposition
    {
        CreateNew = 1,
        CreateAlways = 2,
        OpenExisting = 3,
        OpenAlways = 4,
        TruncateExisting = 5,
    }

    public enum DesiredAccess
    {
        ReadData = 0x00000001,
        Traverse = 0x20,
        ReadAttributes = 0x80,
        WriteAttributes = 0x0100,

        ReadEA = 0x8,
        GenericRead = ReadData | ReadControl | ReadAttributes | ReadEA | Synchronize,
        Delete = 0x10000,
        ReadControl = 0x20000,
        Synchronize = 0x100000,
        AnyContentRead = ReadData | Traverse,
        Read = AnyContentRead,

        GenericWrite = 0x40000000,

    }
    public enum CreationOptions
    {
        Normal = 0x80,
        //OpenDirectory
        BackupSemantics = 0x02000000,
        DeleteOnClose = 0x04000000,
    }

    public enum DesiredShare
    {
        None = 0,
        Read = 1,
        Write = 2,
        Delete = 4,
        Any = Read | Write | Delete,
    }

    public interface IObjectEnumInfo
    {
        public uint Attributes { get; }
        public DateTime CreationTime { get; }
        public DateTime LastAccessTime { get; }
        public DateTime LastWriteTime { get; }
        public ulong Size { get; }
        public string Name { get; }
    }

    public interface Tmp_ContentLayer
    {
        string Root { get; }
        object? Tag { get; }

        void Restart();
    }
}