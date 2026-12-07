using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

using WW.VV.Wrappers.Common;

namespace WW.VV.Wrappers.NTFS;

class NtfsHandle : IHandle
{
    private readonly IntPtr m_Handle;
    private readonly string m_FullPath;

    public NtfsHandle(IntPtr handle, string fullPath)
    {
        this.m_Handle = handle;
        this.m_FullPath = fullPath;
    }

    public void ConfigureNoCleanup()
    {
    }

    public void Dispose()
    {
        NativeMethods.CloseHandle(m_Handle);
    }

    public bool Write(byte[] payload, uint length, out uint bytesWritten, out ErrorCode result)
    {
        bool retVal = NativeMethods.WriteFile(m_Handle, payload, length, out bytesWritten, IntPtr.Zero);

        if (retVal == false)
        {
            result = (ErrorCode) Marshal.GetLastWin32Error();
        }
        else
        {
            result = ErrorCode.Success;
        }

        return retVal;
    }
    public bool Read(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
    {
        bool retVal = NativeMethods.ReadFile(m_Handle, buffer, length, out bytesRead, IntPtr.Zero);

        if (retVal == false)
        {
            result = (ErrorCode)Marshal.GetLastWin32Error();
        }
        else
        {
            result = ErrorCode.Success;
        }

        return retVal;
    }
    public bool ReadLowLevel(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
    {
        NativeMethods.IO_STATUS_BLOCK block = new();

        var ha = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        int retVal = NativeMethods.NtReadFile(m_Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref block, ha.AddrOfPinnedObject(), length, IntPtr.Zero, IntPtr.Zero);

        ha.Free();

        bytesRead = (uint) block.information;

        switch ((uint) retVal)
        {
            case 0xc0000011:    //STATUS_END_OF_FILE
                result = ErrorCode.HandleEof;

                return true;
        }

        result = (ErrorCode)retVal;

        return (result == ErrorCode.Success);
    }
    public bool Seek(int offset, MoveMethod method, out ErrorCode result)
    {
        bool retVal = NativeMethods.SetFilePointerEx(m_Handle, offset, out ulong _, (uint) method);

        if (retVal == false)
        {
            result = (ErrorCode)Marshal.GetLastWin32Error();
        }
        else
        {
            result = ErrorCode.Success;
        }

        return retVal;
    }

    public bool SetAttributes(FileAttributes attributes, out ErrorCode result)
    {
        if (NativeMethods.SetFileAttributes(m_FullPath, (uint) attributes))
        {
            result = ErrorCode.Success;

            return true;
        }

        result = (ErrorCode)Marshal.GetLastWin32Error();

        return false;
    }
    public bool GetAttributes(out FileAttributes attributes, out ErrorCode result)
    {
        uint attributes0 = NativeMethods.GetFileAttributes(m_FullPath);

        if (attributes0 == uint.MaxValue)
        {
            attributes = FileAttributes.Normal;
            result = (ErrorCode)Marshal.GetLastWin32Error();

            return false;
        }

        result = ErrorCode.Success;
        attributes = (FileAttributes) attributes0;

        return true;
    }
    public bool GetFileLength(out ulong length, out ErrorCode result)
    {
        if (NativeMethods.GetFileSizeEx(m_Handle, out long fileSize) == false)
        {
            length = 0;
            result = (ErrorCode)Marshal.GetLastWin32Error();

            return false;
        }

        result = ErrorCode.Success;
        length = (ulong) fileSize;

        return true;
    }
    public bool SetFileLength(ulong length, out ErrorCode result)
    {
        if (NativeMethods.SetFilePointerEx(m_Handle, (long) length, out ulong _, (uint) MoveMethod.FILE_BEGIN) == false)
        {
            result = (ErrorCode)Marshal.GetLastWin32Error();

            return false;
        }

        if (NativeMethods.SetEndOfFile(m_Handle) == false)
        {
            result = (ErrorCode)Marshal.GetLastWin32Error();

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
        NativeMethods.FILETIME creationTimeFt = new(), lastWriteTimeFt = new(), lastAccessTimeFt = new();

        if (NativeMethods.GetFileTime(m_Handle, ref creationTimeFt, ref lastAccessTimeFt, ref lastWriteTimeFt) == false)
        {
            result = (ErrorCode)Marshal.GetLastWin32Error();
            creationTime = DateTime.MinValue;
            lastAccessTime = DateTime.MinValue;
            lastWriteTime = DateTime.MinValue;

            return false;
        }

        result = ErrorCode.Success;
        creationTime = DateTime.FromFileTime(creationTimeFt.Time);
        lastAccessTime = DateTime.FromFileTime(lastAccessTimeFt.Time);
        lastWriteTime = DateTime.FromFileTime(lastWriteTimeFt.Time);

        return (result == ErrorCode.Success);
    }

    public bool SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, out ErrorCode result)
    {
        NativeMethods.FILETIME creationTimeFt = new(), lastWriteTimeFt = new(), lastAccessTimeFt = new();

        if (creationTime != DateTime.MinValue)
        {
            creationTimeFt.Time = creationTime.ToFileTime();
        }

        if (lastAccessTime == DateTime.MaxValue)
        {
            lastAccessTimeFt.LowDateTime = uint.MaxValue;
            lastAccessTimeFt.HighDateTime = uint.MaxValue;
        }
        else if (lastAccessTime != DateTime.MinValue)
        {
            lastAccessTimeFt.Time = lastAccessTime.ToFileTime();
        }

        if (lastWriteTime == DateTime.MaxValue)
        {
            lastWriteTimeFt.LowDateTime = uint.MaxValue;
            lastWriteTimeFt.HighDateTime = uint.MaxValue;
        }
        else if (lastWriteTime != DateTime.MinValue)
        {
            lastWriteTimeFt.Time = lastWriteTime.ToFileTime();
        }

        if (NativeMethods.SetFileTime(m_Handle, ref creationTimeFt, ref lastAccessTimeFt, ref lastWriteTimeFt) == false)
        {
            result = (ErrorCode)Marshal.GetLastWin32Error();

            return false;
        }

        result = ErrorCode.Success;

        return (result == ErrorCode.Success);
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
        names = default;
        result = ErrorCode.InvalidFunction;

        return false;
    }

    public bool GetExtendedAttributeValue(string name, [NotNullWhen(true)] out byte[]? value, out ErrorCode result)
    {
        value = default;
        result = ErrorCode.InvalidFunction;

        return false;
    }

    public bool SetExtendedAttributeValue(string name, byte[] value, bool requireNew, bool requireExisting, out ErrorCode result)
    {
        result = ErrorCode.InvalidFunction;

        return false;
    }

    public bool RemoveExtendedAttributeValue(string name, out ErrorCode result)
    {
        result = ErrorCode.InvalidFunction;

        return false;
    }
}