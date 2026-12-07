using System.Configuration;

using WW.VV.Common.Paths;
using WW.VV.Core.APIs;

namespace WW.VV.Core.APIs
{
    /// <summary>
    /// Represents handle-bound accessor to a volume object (id est file or directory).
    /// </summary>
    /// <remarks>
    /// Lifetime of this accessor corresponds to lifetime of a "handle".
    /// </remarks>
    public interface IVolumeObjectAccessor
    {
        bool IsDirectory { get; }

        void Release(IIoRequestContext context);

        SystemErrorCode Read(ulong m_FileOffset, ref BufferAdapter buffer, uint length, out uint bytesRead, IIoRequestContext? context = null);
        SystemErrorCode Write(bool append, bool constrained, ulong m_FileOffset, ref BufferAdapter buffer, uint length, out uint bytesWritten, IIoRequestContext? context = null);
        SystemErrorCode GetAttributes(ref VolumeObjectAllInformation attributes, IIoRequestContext? context = null);
        SystemErrorCode GetAttributes(IIoRequestContext context, out FileAttributes attributes);
        SystemErrorCode GetSecurityAttributes(IIoRequestContext context, out SecurityAttributes attributes);

        SystemErrorCode SetAttributes(IIoRequestContext context, FileAttributes attributes, SecurityAttributes? securityAttributes);

        VoAccessFlags GrantedAccess { get; }
        CanonicObjectName Name { get; }
        CanonicObjectPath Path { get; }
        INamedObject Object { get; }

        SystemErrorCode SetEndOfFile(ulong offset, IIoRequestContext? context = null);
        SystemErrorCode SetAllocationSize(ulong offset, IIoRequestContext? context = null);
        SystemErrorCode GetDirectoryEntries(List<VolumeObjectEnumInfo> entryInfos, IIoRequestContext? context = null);
        SystemErrorCode GetDirectoryEntry(CanonicObjectName canonicObjectName, out VolumeObjectEnumInfo entryInfo, IIoRequestContext? context = null);
        SystemErrorCode Move(CanonicObjectPath canonicObjectPath, bool replaceIfExists, IIoRequestContext? context = null);
        SystemErrorCode SetDeleteFileInformation(bool setDeleteFlag, IIoRequestContext? context = null);
        SystemErrorCode SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, IIoRequestContext? context = null);
        SystemErrorCode GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, IIoRequestContext? context = null);

        CanonicObjectPath GetPath(IIoRequestContext context);

        ILayerBase Layer { get; }
        ulong ObjectID { get; }

        void HandleCleanup(IIoRequestContext ioRequestContext);
        SystemErrorCode GetExtendedAttributeNames(List<string> eaNames, IIoRequestContext ioRequestContext);
        SystemErrorCode GetExtendedAttributeAccessor(IIoRequestContext ioRequestContext, ObjectName name, ExtendedAttributeAccessMode accessMode, bool existingOnly, out IExtendedAttributeAccessorMaterializer? materializer);
    }

    public interface IDbgEnumInfoSource
    {
        string GetDescription();
    }

    /// <summary>
    /// TODO: Represents enumeration outcome, possibly with just a subset of content valid/required.
    /// </summary>
    public struct VolumeObjectEnumInfo
    {
        public uint Attributes { get; set; }
        public SecurityAttributes SecurityAttributes { get; set; }
        public DateTime CreationTime { get; set; }
        public DateTime LastAccessTime { get; set; }
        public DateTime LastWriteTime { get; set; }
        public ulong Size { get; set; }
        public string Name { get; set; }
        public INamedObject Object { get; set; }

        public bool IsDeleted { get; set; }

        public IDbgEnumInfoSource? DbgObject { get; set;}

        /// <summary>
        /// Numeric file ID/index.
        /// </summary>
        public ulong Id { get; set; }

        public override string ToString()
        {
            return $"{Name}";
        }

        public string ToDbgDesc()
        {
            return $"{Name} ({IsDeleted}, {Attributes})";
        }
    }

    public interface ILayerBase
    {
        public string Name { get; }

        /// <summary>
        /// Mount order of this layer within the volume (determines logical relation to other layers).
        /// </summary>
        public uint Order { get; }
    }

    public enum ExtendedAttributeAccessMode
    {
        Read,
        /// <summary>
        /// Write/delete access.
        /// </summary>
        Write
    }

    public class VolumeObjectEnumInfoNameComparer : IComparer<VolumeObjectEnumInfo>
    {
        public static readonly VolumeObjectEnumInfoNameComparer Default = new();

        public int Compare(VolumeObjectEnumInfo x, VolumeObjectEnumInfo y)
        {
            return string.Compare(x.Name, y.Name, StringComparison.InvariantCulture);
        }
    }
}