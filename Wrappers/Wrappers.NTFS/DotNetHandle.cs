using Microsoft.Win32.SafeHandles;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

using WW.VV.Wrappers.Common;

namespace WW.VV.Wrappers.NTFS;

class DotNetHandle : IHandle
{
    private readonly SafeFileHandle m_Handle;
    private readonly string m_FullPath;

    private long m_FileOffset;

    public DotNetHandle(SafeFileHandle handle, string fullPath)
    {
        this.m_Handle = handle;
        this.m_FullPath = fullPath;
    }

    public void ConfigureNoCleanup()
    {
    }

    public void Dispose()
    {
        m_Handle.Dispose();
    }

    public bool Write(byte[] payload, uint length, out uint bytesWritten, out ErrorCode result)
    {
        try
        {
            RandomAccess.Write(m_Handle, new Span<byte>(payload, 0, (int) length), m_FileOffset);

            result = ErrorCode.Success;
            bytesWritten = length;

            m_FileOffset += bytesWritten;

            return true;
        }
        catch (UnauthorizedAccessException e)
        {
            bytesWritten = 0;
            result = ErrorCode.AccessDenied;

            return false;
        }
    }
    public bool Read(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
    {
        // TODO: Error handling?
        try
        {
            int bytesRead1 = RandomAccess.Read(m_Handle, new Span<byte>(buffer, 0, (int) length), m_FileOffset);

            bytesRead = (uint) bytesRead1;
            result = ErrorCode.Success;

            m_FileOffset += bytesRead1;

            return true;
        }
        catch (UnauthorizedAccessException e)
        {
            bytesRead = 0;
            result = ErrorCode.AccessDenied;

            return false;
        }
    }

    /// <summary>
    /// This is a read operation reporting EOF when attempting to read at or beyond file end.
    /// </summary>
    public bool ReadLowLevel(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
    {
        long fileLength = (new FileInfo(m_FullPath)).Length;

        if (m_FileOffset >= fileLength)
        {
            bytesRead = 0;
            result = ErrorCode.HandleEof;

            return true;
        }

        int bytesRead1 = RandomAccess.Read(m_Handle, new Span<byte>(buffer, 0, (int) length), m_FileOffset);

        bytesRead = (uint) bytesRead1;
        result = ErrorCode.Success;

        m_FileOffset += bytesRead1;

        return true;
    }

    public bool Seek(int offset, MoveMethod method, out ErrorCode result)
    {
        switch (method)
        {
            case MoveMethod.FILE_BEGIN:
                m_FileOffset = offset;
                break;

            case MoveMethod.FILE_CURRENT:
                m_FileOffset += offset;
                break;

            case MoveMethod.FILE_END:
                m_FileOffset = (new FileInfo(m_FullPath)).Length;
                break;

            default:
                result = ErrorCode.InvalidFunction;
                return false;
        }

        result = ErrorCode.Success;

        return true;
    }

    public bool SetAttributes(FileAttributes attributes, out ErrorCode result)
    {
        FileInfo info = new(m_FullPath);

        if ((uint) info.Attributes == uint.MaxValue)
        {
            result = ErrorCode.FileNotFound;

            return false;
        }

        try
        {
            info.Attributes = attributes;
            result = ErrorCode.Success;

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            result = ErrorCode.AccessDenied;
        }

        return false;
    }

    public bool GetAttributes(out FileAttributes attributes, out ErrorCode result)
    {
        FileInfo info = new(m_FullPath);

        if ((uint) info.Attributes == uint.MaxValue)
        {
            attributes = FileAttributes.Normal;
            result = (ErrorCode) Marshal.GetLastWin32Error();

            return false;
        }

        result = ErrorCode.Success;
        attributes = info.Attributes;

        return true;
    }

    public bool SetFileLength(ulong length, out ErrorCode result)
    {
        using FileStream f = new(new SafeFileHandle(m_Handle.DangerousGetHandle(), false), FileAccess.Write);

        f.SetLength((long) length);
        result = ErrorCode.Success;

        return (result == ErrorCode.Success);
    }

    public bool GetFileLength(out ulong length, out ErrorCode result)
    {
        FileInfo info = new(m_FullPath);

        length = (ulong) info.Length;
        result = ErrorCode.Success;

        return (result == ErrorCode.Success);
    }
    public bool GetID(out ulong id, out ErrorCode result)
    {
        // Trivial implementation
        result = ErrorCode.Success;
        id = 0;

        return false;
    }

    public bool SetDeleteFlag(bool set, out ErrorCode result)
    {
        throw new NotImplementedException();

        //NativeMethods.FileInformation info = new();

        //info.FILE_DISPOSITION_INFO.DeleteFile = set;

        //if (NativeMethods.SetFileInformationByHandle(m_Handle, NativeMethods.FileInformationClass.FileDispositionInfo, ref info, Marshal.SizeOf(info.FILE_DISPOSITION_INFO)) == false)
        //{
        //    result = (ErrorCode)Marshal.GetLastWin32Error();

        //    return false;
        //}

        //result = ErrorCode.Success;

        //return (result == ErrorCode.Success);
    }

    public bool GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out ErrorCode result)
    {
        FileInfo info = new(m_FullPath);

        creationTime = info.CreationTime;
        lastAccessTime = info.LastAccessTime;
        lastWriteTime = info.LastWriteTime;

        result = ErrorCode.Success;

        return (result == ErrorCode.Success);
    }

    public bool SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, out ErrorCode result)
    {
        FileInfo info = new(m_FullPath);

        if (creationTime != DateTime.MinValue)
        {
            info.CreationTime = creationTime;
        }

        if (lastAccessTime != DateTime.MinValue)
        {
            info.LastAccessTime = lastAccessTime;
        }

        if (lastWriteTime != DateTime.MinValue)
        {
            info.LastWriteTime = lastWriteTime;
        }

        result = ErrorCode.Success;

        return (result == ErrorCode.Success);
    }

    public IEnumerable<IObjectEnumInfo>? EnumerateObjects(out ErrorCode result)
    {
        var infos = (new DirectoryInfo(m_FullPath)).EnumerateFileSystemInfos();

        result = ErrorCode.Success;

        return infos.Select(i => new DotNetObjectEnumInfo(i)).ToList();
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

        return new DotNetObjectEnumInfo(enumInfo);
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

class DotNetObjectEnumInfo : IObjectEnumInfo
{
    private FileSystemInfo m_EnumInfo;
    public DotNetObjectEnumInfo(FileSystemInfo enumInfo)
    {
        m_EnumInfo = enumInfo;
    }

    public uint Attributes => (uint)m_EnumInfo.Attributes;
    public DateTime CreationTime => m_EnumInfo.CreationTime;
    public DateTime LastAccessTime => m_EnumInfo.LastAccessTime;
    public DateTime LastWriteTime => m_EnumInfo.LastWriteTime;
    public ulong Size => (ulong)((m_EnumInfo is FileInfo fi) ? fi.Length : 0);
    public string Name => m_EnumInfo.Name;
}

class DotNetDirHandle : IHandle
{
    private readonly SafeFileHandle? m_Handle;
    private readonly string m_FullPath;

    private long m_FileOffset;

    public DotNetDirHandle(SafeFileHandle? handle, string fullPath)
    {
        this.m_Handle = handle;
        this.m_FullPath = fullPath;
    }

    public void ConfigureNoCleanup()
    {
    }

    public void Dispose()
    {
        m_Handle?.Dispose();
    }

    public bool Write(byte[] payload, uint length, out uint bytesWritten, out ErrorCode result)
    {
        RandomAccess.Write(m_Handle, new Span<byte>(payload, 0, (int)length), m_FileOffset);

        result = ErrorCode.Success;
        bytesWritten = length;

        m_FileOffset += bytesWritten;

        return true;
    }
    public bool Read(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
    {
        result = ErrorCode.InvalidFunction;
        bytesRead = 0;

        return false;
    }
    public bool ReadLowLevel(byte[] buffer, uint length, out uint bytesRead, out ErrorCode result)
    {
        throw new NotImplementedException();

        //NativeMethods.IO_STATUS_BLOCK block = new();

        //var ha = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        //int retVal = NativeMethods.NtReadFile(m_Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref block, ha.AddrOfPinnedObject(), length, IntPtr.Zero, IntPtr.Zero);

        //ha.Free();

        //bytesRead = (uint) block.information;

        //switch ((uint) retVal)
        //{
        //    case 0xc0000011:    //STATUS_END_OF_FILE
        //        result = ErrorCode.HandleEof;

        //        return true;
        //}

        //result = (ErrorCode)retVal;

        //return (result == ErrorCode.Success);
    }
    public bool Seek(int offset, MoveMethod method, out ErrorCode result)
    {
        switch (method)
        {
            case MoveMethod.FILE_BEGIN:
                m_FileOffset = offset;
                break;

            case MoveMethod.FILE_CURRENT:
                m_FileOffset += offset;
                break;

            case MoveMethod.FILE_END:
                m_FileOffset = (new FileInfo(m_FullPath)).Length;
                break;

            default:
                result = ErrorCode.InvalidFunction;
                return false;
        }

        result = ErrorCode.Success;

        return true;
    }

    public bool SetAttributes(FileAttributes attributes, out ErrorCode result)
    {
        FileInfo info = new(m_FullPath);

        if ((uint)info.Attributes == uint.MaxValue)
        {
            result = ErrorCode.FileNotFound;

            return false;
        }

        result = ErrorCode.Success;
        info.Attributes = attributes;

        return true;
    }

    public bool GetAttributes(out FileAttributes attributes, out ErrorCode result)
    {
        DirectoryInfo dir = new(m_FullPath);

        if ((uint) dir.Attributes == uint.MaxValue)
        {
            attributes = FileAttributes.Normal;
            result = (ErrorCode)Marshal.GetLastWin32Error();

            return false;
        }

        result = ErrorCode.Success;
        attributes = dir.Attributes;

        return true;
    }
    public bool GetFileLength(out ulong length, out ErrorCode result)
    {
        throw new NotImplementedException();

        //if (NativeMethods.GetFileSizeEx(m_Handle, out long fileSize) == false)
        //{
        //    length = 0;
        //    result = (ErrorCode)Marshal.GetLastWin32Error();

        //    return false;
        //}

        //result = ErrorCode.Success;
        //length = (ulong) fileSize;

        //return true;
    }

    public bool SetFileLength(ulong length, out ErrorCode result)
    {
        throw new NotImplementedException();
    }

    public bool GetID(out ulong id, out ErrorCode result)
    {
        // Trivial implementation
        result = ErrorCode.Success;
        id = 0;

        return false;
    }

    public bool SetDeleteFlag(bool set, out ErrorCode result)
    {
        throw new NotImplementedException();

        //NativeMethods.FileInformation info = new();

        //info.FILE_DISPOSITION_INFO.DeleteFile = set;

        //if (NativeMethods.SetFileInformationByHandle(m_Handle, NativeMethods.FileInformationClass.FileDispositionInfo, ref info, Marshal.SizeOf(info.FILE_DISPOSITION_INFO)) == false)
        //{
        //    result = (ErrorCode)Marshal.GetLastWin32Error();

        //    return false;
        //}

        //result = ErrorCode.Success;

        //return (result == ErrorCode.Success);
    }

    public bool GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out ErrorCode result)
    {
        throw new NotImplementedException();

        //NativeMethods.FILETIME creationTimeFt = new(), lastWriteTimeFt = new(), lastAccessTimeFt = new();

        //if (NativeMethods.GetFileTime(m_Handle, ref creationTimeFt, ref lastAccessTimeFt, ref lastWriteTimeFt) == false)
        //{
        //    result = (ErrorCode)Marshal.GetLastWin32Error();
        //    creationTime = DateTime.MinValue;
        //    lastAccessTime = DateTime.MinValue;
        //    lastWriteTime = DateTime.MinValue;

        //    return false;
        //}

        //result = ErrorCode.Success;
        //creationTime = DateTime.FromFileTime(creationTimeFt.Time);
        //lastAccessTime = DateTime.FromFileTime(lastAccessTimeFt.Time);
        //lastWriteTime = DateTime.FromFileTime(lastWriteTimeFt.Time);

        //return (result == ErrorCode.Success);
    }

    public bool SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, out ErrorCode result)
    {
        throw new NotImplementedException();

        //NativeMethods.FILETIME creationTimeFt = new(), lastWriteTimeFt = new(), lastAccessTimeFt = new();

        //if (creationTime != DateTime.MinValue)
        //{
        //    creationTimeFt.Time = creationTime.ToFileTime();
        //}

        //if (lastAccessTime == DateTime.MaxValue)
        //{
        //    lastAccessTimeFt.LowDateTime = uint.MaxValue;
        //    lastAccessTimeFt.HighDateTime = uint.MaxValue;
        //}
        //else if (lastAccessTime != DateTime.MinValue)
        //{
        //    lastAccessTimeFt.Time = lastAccessTime.ToFileTime();
        //}

        //if (lastWriteTime == DateTime.MaxValue)
        //{
        //    lastWriteTimeFt.LowDateTime = uint.MaxValue;
        //    lastWriteTimeFt.HighDateTime = uint.MaxValue;
        //}
        //else if (lastWriteTime != DateTime.MinValue)
        //{
        //    lastWriteTimeFt.Time = lastWriteTime.ToFileTime();
        //}

        //if (NativeMethods.SetFileTime(m_Handle, ref creationTimeFt, ref lastAccessTimeFt, ref lastWriteTimeFt) == false)
        //{
        //    result = (ErrorCode)Marshal.GetLastWin32Error();

        //    return false;
        //}

        //result = ErrorCode.Success;

        //return (result == ErrorCode.Success);
    }

    public IEnumerable<IObjectEnumInfo>? EnumerateObjects(out ErrorCode result)
    {
        var infos = (new DirectoryInfo(m_FullPath)).EnumerateFileSystemInfos();

        result = ErrorCode.Success;

        return infos.Select(i => new DotNetObjectEnumInfo(i)).ToList();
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

        return new DotNetObjectEnumInfo(enumInfo);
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