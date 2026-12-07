using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using WW.VV.Common.Native.Linux;
using WW.VV.Wrappers.Common;
using static WW.VV.Common.Native.Linux.PosixPInvoke;

namespace WW.VV.Wrappers.POSIX
{
    class PosixFileDescriptor : IHandle
    {
        private readonly IntPtr m_Handle;
        private readonly string m_FullPath;

        public PosixFileDescriptor(IntPtr handle, string fullPath)
        {
            this.m_Handle = handle;
            this.m_FullPath = fullPath;
        }

        public void ConfigureNoCleanup()
        {
        }

        public void Dispose()
        {
            PosixPInvoke.close(m_Handle);
        }

        public bool Write(byte[] payload, uint length, out uint bytesWritten, out ErrorCode result)
        {
            long bytesWritten0 = PosixPInvoke.write(m_Handle, payload, length);

            if (bytesWritten0 < 0)
            {
                result = PosixFileSystemWrapper.GetErrorCode();
                bytesWritten = 0;

                return false;
            }
            else
            {
                result = ErrorCode.Success;
                // TODO: Adjust this to be safe (it should be as it since buffer length is uint, but..
                bytesWritten = (uint) bytesWritten0;
            }

            return true;
        }
        public bool Read(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
        {
            long bytesRead0 = PosixPInvoke.read(m_Handle, buffer, length);

            if (bytesRead0 < 0)
            {
                result = PosixFileSystemWrapper.GetErrorCode();
                bytesRead = 0;

                return false;
            }
            else
            {
                // TODO: Adjust this to be safe (it should be as it since buffer length is uint, but..
                bytesRead = (uint) bytesRead0;
                result = ErrorCode.Success;

                return true;
            }
        }
        public bool ReadLowLevel(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
        {
            if (Read(buffer, length, out bytesRead, out result) == false)
            {
                return false;
            }

            if (bytesRead == 0)
            {
                result = ErrorCode.HandleEof;
            }

            return true;
        }

        public bool Seek(int offset, MoveMethod method, out ErrorCode result)
        {
            long finalOffset = PosixPInvoke.lseek(m_Handle, (long) offset, (int) method);

            if (finalOffset == -1)
            {
                result = PosixFileSystemWrapper.GetErrorCode();

                return false;
            }
            else
            {
                result = ErrorCode.Success;

                return true;
            }
        }

        public bool SetAttributes(FileAttributes attributes, out ErrorCode result)
        {
            if (PosixPInvoke.statx(m_Handle, out PosixPInvoke.Statx stats) != 0)
            {
                result = PosixFileSystemWrapper.GetErrorCode();

                return false;
            }

            uint effectiveMode = stats.stx_mode;

            effectiveMode |= ((uint) (PosixPInvoke.AccessMode.S_IRUSR | PosixPInvoke.AccessMode.S_IRGRP | PosixPInvoke.AccessMode.S_IROTH));

            if ((attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly)
            {
                effectiveMode &= ~((uint) (PosixPInvoke.AccessMode.S_IWUSR | PosixPInvoke.AccessMode.S_IWGRP | PosixPInvoke.AccessMode.S_IWOTH));
            }
            else
            {
                effectiveMode |= ((uint) (PosixPInvoke.AccessMode.S_IWUSR | PosixPInvoke.AccessMode.S_IWGRP | PosixPInvoke.AccessMode.S_IWOTH));
            }

            if (PosixPInvoke.fchmod(m_Handle, effectiveMode) != 0)
            {
                result = PosixFileSystemWrapper.GetErrorCode();

                return false;
            }

            result = ErrorCode.Success;

            return true;
        }

        public bool GetAttributes(out FileAttributes attributes, out ErrorCode result)
        {
            attributes = 0;

            if (PosixPInvoke.statx(m_FullPath, out PosixPInvoke.Statx buf) != 0)
            {
                result = PosixFileSystemWrapper.GetErrorCode();

                return false;
            }

            result = ErrorCode.Success;
            attributes = PosixPInvoke.StatToFileAttributes(ref buf);

            return true;
        }

        public bool GetFileLength(out ulong length, out ErrorCode result)
        {
            if (PosixPInvoke.GetFileLengthByHandle(m_Handle, out length) == 0)
            {
                result = ErrorCode.Success;

                return true;
            }

            length = 0;
            result = PosixFileSystemWrapper.GetErrorCode();

            return false;
        }
        public bool SetFileLength(ulong length, out ErrorCode result)
        {
            if (PosixPInvoke.ftruncate(m_Handle, (long) length) != 0)
            {
                result = PosixFileSystemWrapper.GetErrorCode();

                return false;
            }

            result = ErrorCode.Success;

            return true;
        }

        public bool GetID(out ulong id, out ErrorCode result)
        {
            NativeMethods.BY_HANDLE_FILE_INFORMATION info = new();

            if (NativeMethods.GetFileInformationByHandle(m_Handle, ref info) == false)
            {
                id = default;
                result = (ErrorCode)Marshal.GetLastWin32Error();

                return false;
            }

            result = ErrorCode.Success;
            id = info.FileIndex;

            return (result == ErrorCode.Success);
        }

        public bool SetDeleteFlag(bool set, out ErrorCode result)
        {
            NativeMethods.FileInformation info = new();

            info.FILE_DISPOSITION_INFO.DeleteFile = set;

            if (NativeMethods.SetFileInformationByHandle(m_Handle, NativeMethods.FileInformationClass.FileDispositionInfo, ref info, Marshal.SizeOf(info.FILE_DISPOSITION_INFO)) == false)
            {
                result = (ErrorCode)Marshal.GetLastWin32Error();

                return false;
            }

            result = ErrorCode.Success;

            return (result == ErrorCode.Success);
        }

        public bool GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out ErrorCode result)
        {
            creationTime = DateTime.MinValue;
            lastAccessTime = DateTime.MinValue;
            lastWriteTime = DateTime.MinValue;

            if (PosixPInvoke.statx(m_Handle, out PosixPInvoke.Statx stats) != 0)
            {
                result = PosixFileSystemWrapper.GetErrorCode();

                return false;
            }

            creationTime = PosixPInvoke.ToDateTime(stats.stx_ctime);
            lastAccessTime = PosixPInvoke.ToDateTime(stats.stx_atime);
            lastWriteTime = PosixPInvoke.ToDateTime(stats.stx_mtime);

            result = ErrorCode.Success;

            return true;
        }

        public bool SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, out ErrorCode result)
        {
            Timespec[] times = new Timespec[2];

            if (lastAccessTime == DateTime.MaxValue)
            {
                times[0].tv_sec = 0;
                times[0].tv_nsec = PosixPInvoke.UTIME_OMIT;
            }
            else if (lastAccessTime == DateTime.MinValue)
            {
                times[0].tv_sec = 0;
                times[0].tv_nsec = PosixPInvoke.UTIME_NOW;
            }
            else
            {
                times[0] = PosixPInvoke.ToTimespec(lastAccessTime);
            }

            if (lastWriteTime == DateTime.MaxValue)
            {
                times[1].tv_sec = 0;
                times[1].tv_nsec = PosixPInvoke.UTIME_OMIT;
            }
            else if (lastWriteTime == DateTime.MinValue)
            {
                times[1].tv_sec = 0;
                times[1].tv_nsec = PosixPInvoke.UTIME_NOW;
            }
            else if (lastWriteTime != DateTime.MinValue)
            {
                times[1] = PosixPInvoke.ToTimespec(lastWriteTime);
            }

            if (PosixPInvoke.futimens(m_Handle, times) == 0)
            {
                result = ErrorCode.Success;

                return (result == ErrorCode.Success);
            }

            result = PosixFileSystemWrapper.GetErrorCode();

            return false;
        }

        public IEnumerable<IObjectEnumInfo>? EnumerateObjects(out ErrorCode result)
        {
            var infos = (new DirectoryInfo(m_FullPath)).EnumerateFileSystemInfos();

            result = ErrorCode.Success;

            return infos.Select(i => new NtfsObjectEnumInfo(i)).ToList();
        }
        public IObjectEnumInfo? EnumerateObject(string name, out ErrorCode result)
        {
            var enumInfo = (new DirectoryInfo(m_FullPath)).EnumerateFileSystemInfos().Where(i => i.Name == name).FirstOrDefault();

            if (enumInfo == null)
            {
                result = ErrorCode.FileNotFound;

                return null;
            }

            result = ErrorCode.Success;

            return new NtfsObjectEnumInfo(enumInfo);
        }

        class NtfsObjectEnumInfo : IObjectEnumInfo
        {
            private FileSystemInfo m_EnumInfo;
            public NtfsObjectEnumInfo(FileSystemInfo enumInfo)
            {
                m_EnumInfo = enumInfo;
            }

            public uint Attributes => (uint) m_EnumInfo.Attributes;
            public DateTime CreationTime => m_EnumInfo.CreationTime;
            public DateTime LastAccessTime => m_EnumInfo.LastAccessTime;
            public DateTime LastWriteTime => m_EnumInfo.LastWriteTime;
            public ulong Size => (ulong) ((m_EnumInfo is FileInfo fi) ? fi.Length : 0);
            public string Name => m_EnumInfo.Name;
        }

        public bool GetExtendedAttributeNames([NotNullWhen(true)] out IEnumerable<string>? names, out ErrorCode result)
        {
            IoResult ioResult = PosixPInvoke.ListXattrs(m_Handle, out names);

            result = PosixFileSystemWrapper.ConvertErrorCode(ioResult);

            return (result == ErrorCode.Success);
        }

        public bool GetExtendedAttributeValue(string name, [NotNullWhen(true)] out byte[]? value, out ErrorCode result)
        {
            IoResult ioResult = PosixPInvoke.GetXattr(m_Handle, name, out value);

            result = PosixFileSystemWrapper.ConvertErrorCode(ioResult);

            return (result == ErrorCode.Success);
        }

        public bool SetExtendedAttributeValue(string name, byte[] value, bool requireNew, bool requireExisting, out ErrorCode result)
        {
            IoResult ioResult = PosixPInvoke.SetXattr(m_Handle, name, value, requireExisting ? XattrFlags.XATTR_REPLACE : (requireNew ? XattrFlags.XATTR_CREATE : XattrFlags.XATTR_CREATE_OR_REPLACE));

            result = PosixFileSystemWrapper.ConvertErrorCode(ioResult);

            return (result == ErrorCode.Success);
        }

        public bool RemoveExtendedAttributeValue(string name, out ErrorCode result)
        {
            IoResult ioResult = PosixPInvoke.RemoveXattr(m_Handle, name);

            result = PosixFileSystemWrapper.ConvertErrorCode(ioResult);

            return (result == ErrorCode.Success);
        }
    }
}