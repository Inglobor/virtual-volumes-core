using Microsoft.Extensions.Logging;

using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Security.AccessControl;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer.Standard;
using WW.VV.Core;
using WW.VV.Core.Helpers;

namespace WW.VV.Adapters.TFS
{
    // Note: This is Windows-only, obviously!
    // TODO: Add some sort of "this really is for Windows, this file is Windows-only etc."

    /// <summary>
    /// Implements TFS interface through VV volume.
    /// </summary>
    partial class FileSystem : FileSystemBase
    {
        private FileSystemHost? m_Host;
        private readonly string m_VolumeLabel;
        private readonly Volume m_Volume;
        private readonly IObjectNameProvider m_ObjectNameProvider;

        private readonly Stack<IoRequestContext> m_RequestContextCache = new(16);

        public delegate void FileSystemFailureDelegate(string message);

        public event FileSystemFailureDelegate FileSystemFailure;

        private IoRequestContext AcquireIoRequestContext()
        {
            lock (m_RequestContextCache)
            {
                if (m_RequestContextCache.Count > 0)
                {
                    return m_RequestContextCache.Pop();
                }
            }

            return m_Volume.CreateRequestContext();
        }
        private void ReleaseIoRequestContext(IoRequestContext context)
        {
            context.Reset();

            lock (m_RequestContextCache)
            {
                m_RequestContextCache.Push(context);
            }
        }

        public FileSystem(Volume volume, IObjectNameProvider objectNameProvider)
        {
            this.m_Volume = volume;
            this.m_ObjectNameProvider = objectNameProvider;

            m_VolumeLabel = "Test dummy";
        }

        private static int s_SerialNumber = 1;

        public override int Init(object Host)
        {
            if (Host is not FileSystemHost host)
            {
                throw new InvalidOperationException();
            }

            m_Host = host;

            m_Host.SectorSize = 4096;
            m_Host.SectorsPerAllocationUnit = 1;

            m_Host.CasePreservedNames = true;
            m_Host.CaseSensitiveSearch = false;

            m_Host.VolumeCreationTime = (ulong)DateTime.UtcNow.ToFileTime();
            m_Host.VolumeSerialNumber = (uint)Interlocked.Increment(ref s_SerialNumber);
            //m_Host.VolumeInfoTimeout = -1;

            m_Host.ReparsePoints = false;
            m_Host.ReparsePointsAccessCheck = false;
            m_Host.UnicodeOnDisk = false;
            m_Host.NamedStreams = false;
            m_Host.PostCleanupWhenModifiedOnly = false;
            m_Host.PassQueryDirectoryFileName = true;
            m_Host.ExtendedAttributes = false;
            m_Host.WslFeatures = false;
            m_Host.RejectIrpPriorToTransact0 = true;
            m_Host.RejectIrpPriorToTransact0 = false;

            //m_Host.DeviceControl = true;

            m_Host.PersistentAcls = false;

            InitFixedSddl();

            //return base.Init(Host);
            return STATUS_SUCCESS;
        }
        public override int Open(string FileName, uint CreateOptions, uint GrantedAccess, out object? FileNode, out object? FileDesc, out TFS_Tmp.FileInfo FileInfo, out string NormalizedName)
        {
            var ioRequestContext = AcquireIoRequestContext();
            CanonicObjectPath? objectPath = null;

            try
            {
                FileDesc = default;
                FileInfo = default;
                NormalizedName = FileName;
                FileNode = default;

                //bool openingDirectory = ((CreateOptions & FILE_DIRECTORY_FILE) != 0);

                VOAQueryResult result = new();

                objectPath = CanonicObjectPath.CreatePath(m_ObjectNameProvider, FileName, ioRequestContext.CanonicObjectNameCache);

                var accessor = m_Volume.GetVolumeObjectAccessor(objectPath!, (VoAccessFlags)GrantedAccess, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, ref result, context: ioRequestContext);

                if (accessor == null)
                {
                    return SystemErrorCodeToNTStatus(result.SystemErrorCode);
                }

                FileNode = AcquireApiContext(ioRequestContext, accessor);

                var infoResult = GetPostOpFileInfo(ioRequestContext, ref FileInfo, accessor);

                System.Diagnostics.Debug.Assert(infoResult == SystemErrorCode.Success);

                return SystemErrorCodeToNTStatus(result.SystemErrorCode);
            }
            finally
            {
                ioRequestContext.CanonicObjectNameCache.Release(objectPath);
                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        private static int SystemErrorCodeToNTStatus(SystemErrorCode errorCode)
        {
            return errorCode switch
            {
                SystemErrorCode.Success => STATUS_SUCCESS,
                SystemErrorCode.InvalidFunction => STATUS_ILLEGAL_FUNCTION,
                SystemErrorCode.FileNotFound => STATUS_OBJECT_NAME_NOT_FOUND,
                SystemErrorCode.PathNotFound => STATUS_OBJECT_PATH_NOT_FOUND,
                SystemErrorCode.AccessDenied => STATUS_ACCESS_DENIED,
                SystemErrorCode.InvalidHandle => STATUS_INVALID_HANDLE,
                SystemErrorCode.WriteFault => unchecked((int)0x8007001D),
                SystemErrorCode.ReadFault => unchecked((int)0x8007001E),
                SystemErrorCode.SharingViolation => STATUS_SHARING_VIOLATION,
                SystemErrorCode.FileExists => STATUS_OBJECT_NAME_COLLISION,//return STATUS_OBJECT_NAME_EXISTS;
                SystemErrorCode.InvalidParameter => STATUS_INVALID_PARAMETER,
                SystemErrorCode.AlreadyExists => STATUS_OBJECT_NAME_COLLISION,
                SystemErrorCode.NotSupported => STATUS_NOT_SUPPORTED,
                SystemErrorCode.DirectoryNotEmpty => STATUS_DIRECTORY_NOT_EMPTY,
                SystemErrorCode.HandleEOF => STATUS_END_OF_FILE,
                //SystemErrorCode.EndOfFile => STATUS_END_OF_FILE,
                _ => throw new NotImplementedException($"Error code '{errorCode}' has no translation to NTStatus in place"),
            };
        }

        public override int CanDelete(object FileNode, object FileDesc, string FileName)
        {
            throw new NotImplementedException();
            //return base.CanDelete(FileNode, FileDesc, FileName);
        }
        public override void Cleanup(object FileNode, object FileDesc, string FileName, uint Flags)
        {
            var ioRequestContext = AcquireIoRequestContext();
            IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

            try
            {
                // There's no specific cleanup being done at the moment
                if (accessor != null)
                {
                    accessor.HandleCleanup(ioRequestContext);
                }
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        public override void Close(object FileNode, object FileDesc)
        {
            var ioRequestContext = AcquireIoRequestContext();
            IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

            try
            {
                if (accessor != null)
                {
                    accessor.Release(ioRequestContext);
                }

                ReleaseApiContext(ioRequestContext, FileNode);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        public override int Control(object FileNode, object FileDesc, uint ControlCode, IntPtr InputBuffer, uint InputBufferLength, IntPtr OutputBuffer, uint OutputBufferLength, out uint BytesTransferred)
        {
            return base.Control(FileNode, FileDesc, ControlCode, InputBuffer, InputBufferLength, OutputBuffer, OutputBufferLength, out BytesTransferred);
        }
        public override int Create(string FileName, uint CreateOptions, uint GrantedAccess, uint FileAttributes, byte[] SecurityDescriptor, ulong AllocationSize, out object FileNode, out object FileDesc, out TFS_Tmp.FileInfo FileInfo, out string NormalizedName)
        {
            return base.Create(FileName, CreateOptions, GrantedAccess, FileAttributes, SecurityDescriptor, AllocationSize, out FileNode, out FileDesc, out FileInfo, out NormalizedName);
        }
        public override int CreateEx(string FileName, uint CreateOptions, uint GrantedAccess, uint FileAttributes, byte[] SecurityDescriptor, ulong AllocationSize, IntPtr ExtraBuffer, uint ExtraLength, bool ExtraBufferIsReparsePoint, out object? FileNode, out object? FileDesc, out TFS_Tmp.FileInfo FileInfo, out string NormalizedName)
        {
            var ioRequestContext = AcquireIoRequestContext();
            CanonicObjectPath? objectPath = null;

            try
            {
                FileDesc = null;
                FileInfo = new();
                NormalizedName = FileName;
                FileNode = null;

                bool openingDirectory = ((CreateOptions & FILE_DIRECTORY_FILE) != 0);

                VOAQueryResult result = new();

                objectPath = CanonicObjectPath.CreatePath(m_ObjectNameProvider, FileName, ioRequestContext.CanonicObjectNameCache);

                var accessor = m_Volume.GetVolumeObjectAccessor(objectPath!, (VoAccessFlags)GrantedAccess, VoShareModeX.Any, VoCreationDispositionX.CreateNew, openingDirectory ? VoAccessorOptions.OpenDirectory : VoAccessorOptions.Standard, ref result, context: ioRequestContext);

                if (accessor == null)
                {
                    return SystemErrorCodeToNTStatus(result.SystemErrorCode);
                }

                FileNode = AcquireApiContext(ioRequestContext, accessor);

                var infoResult = GetPostOpFileInfo(ioRequestContext, ref FileInfo, accessor);

                System.Diagnostics.Debug.Assert(infoResult == SystemErrorCode.Success);

                return SystemErrorCodeToNTStatus(result.SystemErrorCode);
            }
            finally
            {
                ioRequestContext.CanonicObjectNameCache.Release(objectPath);

                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        private SystemErrorCode GetPostOpFileInfo(IoRequestContext context, ref TFS_Tmp.FileInfo FileInfo, IVolumeObjectAccessor accessor)
        {
            VolumeObjectAllInformation attributeData = new();
            var result = accessor.GetAttributes(ref attributeData, context);

            FileInfo.FileAttributes = attributeData.Attributes;
            FileInfo.AllocationSize = attributeData.AllocationSize;
            FileInfo.FileSize = attributeData.FileSize;
            FileInfo.CreationTime = attributeData.CreationTime.ToUlongFileTime();
            FileInfo.LastAccessTime = attributeData.LastAccessTime.ToUlongFileTime();
            FileInfo.LastWriteTime = attributeData.LastWriteTime.ToUlongFileTime();
            FileInfo.ChangeTime = attributeData.LastWriteTime.ToUlongFileTime();
            FileInfo.IndexNumber = attributeData.Id;

            return result;
        }

        public override int DeleteReparsePoint(object FileNode, object FileDesc, string FileName, byte[] ReparseData)
        {
            return base.DeleteReparsePoint(FileNode, FileDesc, FileName, ReparseData);
        }
        public override bool Equals(object? obj)
        {
            return base.Equals(obj);
        }
        public override int ExceptionHandler(Exception ex)
        {
            return base.ExceptionHandler(ex);
        }
        public override int Flush(object FileNode, object FileDesc, out TFS_Tmp.FileInfo FileInfo)
        {
            FileInfo = default;

            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                // TODO: Propagate this to volume for some sort of handling?
                if (accessor == null)
                {
                    return STATUS_INVALID_HANDLE;
                }

                var infoResult = GetPostOpFileInfo(ioRequestContext, ref FileInfo, accessor);

                return SystemErrorCodeToNTStatus(infoResult);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }
        public override int GetDirInfoByName(object FileNode, object FileDesc, string FileName, out string? NormalizedName, out TFS_Tmp.FileInfo FileInfo)
        {
            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                FileInfo = new();
                NormalizedName = default;

                if (FileName == "." || FileName == "..")
                {
                    System.Diagnostics.Debug.Assert(false);
                }

                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                if (accessor == null)
                {
                    return STATUS_INVALID_PARAMETER;
                }

                SystemErrorCode retVal = accessor.GetDirectoryEntry(m_Volume.GetObjectName(FileName), out VolumeObjectEnumInfo entryInfo, context: ioRequestContext);

                FileInfo = default;

                if (retVal == SystemErrorCode.Success)
                {
                    FillObjectInfo(ref FileInfo, entryInfo);
                    NormalizedName = entryInfo.Name;
                }
                else
                {
                }

                return SystemErrorCodeToNTStatus(retVal);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        public override int GetEa(object FileNode, object FileDesc, IntPtr Ea, uint EaLength, out uint BytesTransferred)
        {
            return base.GetEa(FileNode, FileDesc, Ea, EaLength, out BytesTransferred);
        }
        public override bool GetEaEntry(object FileNode, object FileDesc, ref object Context, out string EaName, out byte[] EaValue, out bool NeedEa)
        {
#warning TODO: Check semantics and begin implementing? I maybe want to do the "get entry" instead?
            // This should be similar to what is being done for directory content/enumeration, but with a read?
            // I can/should use context to determine where the enumeration is now


            // See         private DirectoryEnumerationContext? GetDirectoryEnumContext(object fileNode)




            return base.GetEaEntry(FileNode, FileDesc, ref Context, out EaName, out EaValue, out NeedEa);
        }
        public override int GetFileInfo(object FileNode, object FileDesc, out TFS_Tmp.FileInfo FileInfo)
        {
            FileInfo = default;

            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                if (accessor == null)
                {
                    return STATUS_INVALID_HANDLE;
                }

                var infoResult = GetPostOpFileInfo(ioRequestContext, ref FileInfo, accessor);

                return SystemErrorCodeToNTStatus(infoResult);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }
        public override int GetHashCode()
        {
            return base.GetHashCode();
        }
        public override int GetReparsePoint(object FileNode, object FileDesc, string FileName, ref byte[] ReparseData)
        {
            return base.GetReparsePoint(FileNode, FileDesc, FileName, ref ReparseData);
        }
        public override int GetReparsePointByName(string FileName, bool IsDirectory, ref byte[] ReparseData)
        {
            return base.GetReparsePointByName(FileName, IsDirectory, ref ReparseData);
        }
        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        public override int GetSecurity(object FileNode, object FileDesc, ref byte[] SecurityDescriptor)
        {
            string RootSddl = "O:BAG:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;FA;;;WD)";
            RawSecurityDescriptor desc = new(RootSddl);

            SecurityDescriptor = new byte[desc.BinaryLength];
            desc.GetBinaryForm(SecurityDescriptor, 0);

            return STATUS_SUCCESS;
        }

        private byte[] m_FixedSecurityDescriptor;

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private void InitFixedSddl()
        {
            string RootSddl = "O:BAG:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;FA;;;WD)";
            RawSecurityDescriptor desc = new(RootSddl);

            m_FixedSecurityDescriptor = new byte[desc.BinaryLength];
            desc.GetBinaryForm(m_FixedSecurityDescriptor, 0);
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        public override int GetSecurityByName(string FileName, out uint FileAttributes, ref byte[] SecurityDescriptor)
        {
            FileAttributes = default;
            //SecurityDescriptor = null;
            CanonicObjectPath? objectPath = null;

            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                // Check whether the file exists in the first place, get the accessor (since I don't have any context here)
                VOAQueryResult result = new();
             
                objectPath = CanonicObjectPath.CreatePath(m_ObjectNameProvider, FileName, ioRequestContext.CanonicObjectNameCache);

                var accessor = m_Volume.GetVolumeObjectAccessor(objectPath!, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, ref result, context: ioRequestContext);

                //errorCode = (ErrorCode)result.SystemErrorCode;

                if (accessor == null)
                {
                    return SystemErrorCodeToNTStatus(result.SystemErrorCode);
                }

                VolumeObjectAllInformation attributeData = new();

                var retVal = accessor.GetAttributes(ref attributeData, context: ioRequestContext);

                System.Diagnostics.Debug.Assert(retVal == SystemErrorCode.Success);

                FileAttributes = attributeData.Attributes;

                accessor.Release(ioRequestContext);

                //string RootSddl = "O:BAG:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;FA;;;WD)";
                //RawSecurityDescriptor desc = new(RootSddl);

                //SecurityDescriptor = new byte[desc.BinaryLength];
                //desc.GetBinaryForm(SecurityDescriptor, 0);

                SecurityDescriptor = m_FixedSecurityDescriptor;

                return STATUS_SUCCESS;
            }
            finally
            {
                ioRequestContext.CanonicObjectNameCache.Release(objectPath);

                ReleaseIoRequestContext(ioRequestContext);
            }
        }
        public override bool GetStreamEntry(object FileNode, object FileDesc, ref object Context, out string StreamName, out ulong StreamSize, out ulong StreamAllocationSize)
        {
            return base.GetStreamEntry(FileNode, FileDesc, ref Context, out StreamName, out StreamSize, out StreamAllocationSize);
        }
        public override int GetStreamInfo(object FileNode, object FileDesc, IntPtr Buffer, uint Length, out uint BytesTransferred)
        {
            return base.GetStreamInfo(FileNode, FileDesc, Buffer, Length, out BytesTransferred);
        }
        public override int GetVolumeInfo(out VolumeInfo VolumeInfo)
        {
            // TODO: This needs to come from the system/host drive etc.
            VolumeInfo = new();
            VolumeInfo.FreeSize = (ulong) 1024 * 1024 * 1024 * 1024;
            VolumeInfo.TotalSize = (ulong) 1024 * 1024 * 1024 * 1024;
            VolumeInfo.SetVolumeLabel(m_VolumeLabel);

            return STATUS_SUCCESS;
        }
        public override int Mounted(object Host)
        {
            return base.Mounted(Host);
        }
        public override int Overwrite(object FileNode, object FileDesc, uint FileAttributes, bool ReplaceFileAttributes, ulong AllocationSize, out TFS_Tmp.FileInfo FileInfo)
        {
            return OverwriteEx(FileNode, FileDesc, FileAttributes, ReplaceFileAttributes, AllocationSize, 0, 0, out FileInfo);
        }
        public override int OverwriteEx(object FileNode, object FileDesc, uint FileAttributes, bool ReplaceFileAttributes, ulong AllocationSize, IntPtr Ea, uint EaLength, out TFS_Tmp.FileInfo FileInfo)
        {
            FileInfo = new();

            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                if (accessor == null)
                {
                    return STATUS_INVALID_PARAMETER;
                }

                SystemErrorCode result = accessor.SetEndOfFile(0, context: ioRequestContext);

                if (result != SystemErrorCode.Success)
                {
                    return NtStatusFromWin32((uint)result);
                }

                var infoResult = GetPostOpFileInfo(ioRequestContext, ref FileInfo, accessor);

                return SystemErrorCodeToNTStatus(infoResult);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }
        public override int Read(object FileNode, object FileDesc, IntPtr Buffer, ulong Offset, uint Length, out uint BytesTransferred)
        {
            BytesTransferred = default;

            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                if (accessor == null)
                {
                    m_Volume.Logger.LogWarning("TFS file system: illegal read");

                    return STATUS_ILLEGAL_FUNCTION;
                }

                return Read_Impl(ioRequestContext, accessor, FileDesc, Buffer, Offset, Length, out BytesTransferred);
            }
            catch (Exception error)
            {
                FileSystemFailure?.Invoke($"{nameof(Read)}: {error}");

                BytesTransferred = 0;

                m_Volume.Logger.LogWarning("TFS file system: read fault: {error}", error);

                return SystemErrorCodeToNTStatus(SystemErrorCode.ReadFault);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        class DirectoryEnumerationContext : IEnumerator<VolumeObjectEnumInfo>
        {
            private readonly List<VolumeObjectEnumInfo> m_Infos;
            private int m_Index = 0;

            public DirectoryEnumerationContext(List<VolumeObjectEnumInfo> infos)
            {
                m_Infos = infos;
            }

            public VolumeObjectEnumInfo Current => m_Infos[m_Index];

            object IEnumerator.Current => m_Infos[m_Index];

            public void Dispose()
            {
            }

            public bool MoveNext()
            {
                m_Index++;

                return (m_Index < m_Infos.Count);
            }

            public void Reset()
            {
                m_Index = 0;
            }
            public bool Valid => (m_Index < m_Infos.Count);

            internal void SeekToEntry(string marker)
            {
                if (marker == null)
                {
                    throw new ArgumentNullException(nameof(marker));
                }

                if (m_Index > 2)
                {
                    Int32 comparisonResult = string.Compare(marker, m_Infos[m_Index - 3].Name, StringComparison.InvariantCulture);

                    if (comparisonResult == 0)
                    {
                        m_Index -= 2;

                        return;
                    }
                    else if (comparisonResult < 0)
                    {
                        SeekToMarker_FullSearch(marker);

                        return;
                    }
                }

                if (m_Index > 1)
                {
                    Int32 comparisonResult = string.Compare(marker, m_Infos[m_Index - 2].Name, StringComparison.InvariantCulture);

                    if (comparisonResult == 0)
                    {
                        m_Index -= 1;

                        return;
                    }
                }

                SeekToMarker_FullSearch(marker);
            }

            private void SeekToMarker_FullSearch(string marker)
            {
                Reset();

                int markerLocation = BinarySearchIndexOf(m_Infos, marker);

                if (markerLocation < 0)
                {
                    // WTF, should not happen really
                    m_Index = (~markerLocation) + 1;
                }
                else
                {
                    m_Index = markerLocation + 1;
                }
            }

            public static Int32 BinarySearchIndexOf(List<VolumeObjectEnumInfo> list, string keyName)
            {
                if (list == null)
                {
                    throw new ArgumentNullException(nameof(list));
                }

                Int32 lower = 0;
                Int32 upper = list.Count - 1;

                while (lower <= upper)
                {
                    Int32 middle = lower + (upper - lower) / 2;
                    Int32 comparisonResult = string.Compare(keyName, list[middle].Name, StringComparison.InvariantCulture);

                    if (comparisonResult == 0)
                        return middle;
                    else if (comparisonResult < 0)
                        upper = middle - 1;
                    else
                        lower = middle + 1;
                }

                return ~lower;
            }
        }

        public override bool ReadDirectoryEntry(object FileNode, object FileDesc, string Pattern, string Marker, ref object Context, out string? FileName, out TFS_Tmp.FileInfo FileInfo)
        {
            FileName = default;
            FileInfo = default;

            if (FileNode is not LocalApiContext apiContext)
            {
                // TODO: Emit error
                return false;
            }

            DirectoryEnumerationContext? enumerationContext = null;

            if (Context != null)
            {
                // This is continued enumeration session, just re-use context
                // ...and ignore the marker
                // Debug.Assert(Marker == null);

                enumerationContext = (Context as DirectoryEnumerationContext);

                Debug.Assert(enumerationContext != null);
            }
            else if (Marker != null)
            {
                // This is continued enumeration, new session. Re-use context, but sync it to the marker.
                Debug.Assert(Context == null);
                Debug.Assert(apiContext.EnumerationContext != null);

                enumerationContext = apiContext.EnumerationContext;
                enumerationContext.SeekToEntry(Marker);

                if (enumerationContext.Valid == false)
                {
                    apiContext.ClearEnumerationContext();

                    return false;
                }

                Context = enumerationContext;
            }
            else
            {
                // Start of the enumeration
                Debug.Assert(apiContext.EnumerationContext == null);

                apiContext.ClearEnumerationContext();

                enumerationContext = GetDirectoryEnumContext(FileNode);

                if (enumerationContext == null)
                {
                    return false;
                }

                apiContext.SetEnumerationContext(enumerationContext);
                Context = enumerationContext;
            }

            while (enumerationContext.Valid)
            {
                var current = enumerationContext.Current;

                enumerationContext.MoveNext();

                FileInfo = new TFS_Tmp.FileInfo();
                FillObjectInfo(ref FileInfo, current);
                FileName = current.Name;

                return true;
            }

            return false;
        }

        private static void FillObjectInfo(ref TFS_Tmp.FileInfo fileInfo, VolumeObjectEnumInfo objectInfo)
        {
            fileInfo.FileAttributes = objectInfo.Attributes;

            fileInfo.AllocationSize = objectInfo.Size;
            fileInfo.FileSize = objectInfo.Size;

            fileInfo.CreationTime = (ulong)objectInfo.CreationTime.ToFileTimeUtc();
            fileInfo.LastAccessTime = (ulong)objectInfo.LastAccessTime.ToFileTimeUtc();
            fileInfo.LastWriteTime = (ulong)objectInfo.LastWriteTime.ToFileTimeUtc();
            fileInfo.ChangeTime = (ulong)objectInfo.LastWriteTime.ToFileTimeUtc();
        }

        private DirectoryEnumerationContext? GetDirectoryEnumContext(object fileNode)
        {
            IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(fileNode);

            if ((accessor == null) || (accessor.IsDirectory == false))
            {
                return null;
            }

            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                List<VolumeObjectEnumInfo> entryInfos = new();

                accessor.GetDirectoryEntries(entryInfos, context: ioRequestContext);

                entryInfos.Sort(VolumeObjectEnumInfoNameComparer.Default);

                return new DirectoryEnumerationContext(entryInfos);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        public override int Rename(object FileNode, object FileDesc, string FileName, string NewFileName, bool ReplaceIfExists)
        {
            var ioRequestContext = AcquireIoRequestContext();
            CanonicObjectPath? objectPath = null;

            try
            {
                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                if (accessor == null)
                {
                    return STATUS_INVALID_HANDLE;
                }

                objectPath = CanonicObjectPath.CreatePath(m_ObjectNameProvider, NewFileName, ioRequestContext.CanonicObjectNameCache);

                SystemErrorCode retVal = accessor.Move(objectPath!, ReplaceIfExists, context: ioRequestContext);

                return SystemErrorCodeToNTStatus(retVal);
            }
            finally
            {
                ioRequestContext.CanonicObjectNameCache.Release(objectPath);
                ReleaseIoRequestContext(ioRequestContext);
            }
        }
        public override int ResolveReparsePoints(string FileName, uint ReparsePointIndex, bool ResolveLastPathComponent, out IoStatusBlock IoStatus, IntPtr Buffer, IntPtr PSize)
        {
            return base.ResolveReparsePoints(FileName, ReparsePointIndex, ResolveLastPathComponent, out IoStatus, Buffer, PSize);
        }
        public override int SetBasicInfo(object FileNode, object FileDesc, uint FileAttributes, ulong CreationTime, ulong LastAccessTime, ulong LastWriteTime, ulong ChangeTime, out TFS_Tmp.FileInfo FileInfo)
        {
            FileInfo = default;

            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                if (accessor == null)
                {
                    return STATUS_ILLEGAL_FUNCTION;
                }

                if (FileAttributes != uint.MaxValue)
                {
                    SystemErrorCode retVal0 = accessor.SetAttributes(context: ioRequestContext, attributes: (System.IO.FileAttributes) FileAttributes, new());

                    if (retVal0 != SystemErrorCode.Success)
                    {
                        return SystemErrorCodeToNTStatus(retVal0);
                    }
                }

                if ((CreationTime != 0) || (LastAccessTime != 0) || (LastWriteTime != 0))
                {
                    SystemErrorCode retVal0 = accessor.SetTimes(CreationTime == 0 ? DateTime.MinValue : DateTime.FromFileTime((long)CreationTime),
                        LastAccessTime == 0 ? DateTime.MinValue : DateTime.FromFileTime((long)LastAccessTime),
                        LastWriteTime == 0 ? DateTime.MinValue : DateTime.FromFileTime((long)LastWriteTime), context: ioRequestContext);

                    if (retVal0 != SystemErrorCode.Success)
                    {
                        return SystemErrorCodeToNTStatus(retVal0);
                    }
                }

                var infoResult = GetPostOpFileInfo(ioRequestContext, ref FileInfo, accessor);

                System.Diagnostics.Debug.Assert(infoResult == SystemErrorCode.Success);

                return SystemErrorCodeToNTStatus(infoResult);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        public override int SetDelete(object FileNode, object FileDesc, string FileName, bool DeleteFile)
        {
            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                if (accessor == null)
                {
                    return STATUS_ILLEGAL_FUNCTION;
                }

                SystemErrorCode retVal0 = accessor.SetDeleteFileInformation(DeleteFile, context: ioRequestContext);

                return SystemErrorCodeToNTStatus(retVal0);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }
        public override int SetEa(object FileNode, object FileDesc, IntPtr Ea, uint EaLength, out TFS_Tmp.FileInfo FileInfo)
        {
            return base.SetEa(FileNode, FileDesc, Ea, EaLength, out FileInfo);
        }
        public override int SetEaEntry(object FileNode, object FileDesc, ref object Context, string EaName, byte[] EaValue, bool NeedEa)
        {
            return base.SetEaEntry(FileNode, FileDesc, ref Context, EaName, EaValue, NeedEa);
        }
        public override int SetFileSize(object FileNode, object FileDesc, ulong NewSize, bool SetAllocationSize, out TFS_Tmp.FileInfo FileInfo)
        {
            FileInfo = new();
            
            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                if (accessor == null)
                {
                    return STATUS_INVALID_PARAMETER;
                }

                SystemErrorCode result;

                if (SetAllocationSize)
                {
                    result = accessor.SetAllocationSize(NewSize, context: ioRequestContext);
                }
                else
                {
                    result = accessor.SetEndOfFile(NewSize, context: ioRequestContext);
                }

                if (result != SystemErrorCode.Success)
                {
                    return NtStatusFromWin32((uint)result);
                }

                var infoResult = GetPostOpFileInfo(ioRequestContext, ref FileInfo, accessor);

                return SystemErrorCodeToNTStatus(infoResult);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        public override int SetReparsePoint(object FileNode, object FileDesc, string FileName, byte[] ReparseData)
        {
            return base.SetReparsePoint(FileNode, FileDesc, FileName, ReparseData);
        }
        public override int SetSecurity(object FileNode, object FileDesc, AccessControlSections Sections, byte[] SecurityDescriptor)
        {
            return base.SetSecurity(FileNode, FileDesc, Sections, SecurityDescriptor);
        }
        public override int SetVolumeLabel(string VolumeLabel, out VolumeInfo VolumeInfo)
        {
            return base.SetVolumeLabel(VolumeLabel, out VolumeInfo);
        }
        public override void Unmounted(object Host)
        {
            base.Unmounted(Host);
        }
        public override int Write(object FileNode, object FileDesc, IntPtr Buffer, ulong Offset, uint Length, bool WriteToEndOfFile, bool ConstrainedIo, out uint BytesTransferred, out TFS_Tmp.FileInfo FileInfo)
        {
            BytesTransferred = default;
            FileInfo = default;

            var ioRequestContext = AcquireIoRequestContext();

            try
            {
                IVolumeObjectAccessor? accessor = TryGetAccessorFromApiContext(FileNode);

                if (accessor == null)
                {
                    return STATUS_ILLEGAL_FUNCTION;
                }

                return Write_Impl(ioRequestContext, accessor, FileDesc, Buffer, Offset, Length, WriteToEndOfFile, ConstrainedIo, out BytesTransferred, out FileInfo);
            }
            catch (Exception error)
            {
                FileSystemFailure?.Invoke($"{nameof(Write)}: {error}");

                BytesTransferred = 0;
                FileInfo = default;

                m_Volume.Logger.LogWarning("TFS file system: write fault: {error}", error);

                return SystemErrorCodeToNTStatus(SystemErrorCode.WriteFault);
            }
            finally
            {
                ReleaseIoRequestContext(ioRequestContext);
            }
        }

        private static object AcquireApiContext(IoRequestContext ioRequestContext, IVolumeObjectAccessor accessor)
        {
            return new LocalApiContext(accessor);
        }

        private static IVolumeObjectAccessor? TryGetAccessorFromApiContext(object? context)
        {
            if (context is not LocalApiContext apiContext)
            {
                return null;
            }

            return apiContext.Accessor;
        }

        private void ReleaseApiContext(IoRequestContext ioRequestContext, object fileNode)
        {
            // throw new NotImplementedException();
        }

        // TODO: Method for releasing the context

        class LocalApiContext
        {
            public IVolumeObjectAccessor Accessor { get; init; }

            public DirectoryEnumerationContext? EnumerationContext { get; private set; }

            public LocalApiContext(IVolumeObjectAccessor accessor)
            {
                Accessor = accessor;
            }

            public void SetEnumerationContext(DirectoryEnumerationContext context)
            {
                EnumerationContext = context;
            }

            public void ClearEnumerationContext()
            {
                EnumerationContext = null;
            }
        }
    }
}