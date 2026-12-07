using System.Runtime.InteropServices;
using WW.VV.Common.Native.Linux;
using WW.VV.Wrappers.Common;
using static WW.VV.Common.Native.Linux.PosixPInvoke;

namespace WW.VV.Wrappers.POSIX;

public class NtfsFileSystemWrapper : WindowsFileSystemWrapperBase, Tmp_ContentLayer
{
    public NtfsFileSystemWrapper(string testSpaceRootSuffix, object? tag = null) :
        base(Path.Combine(Path.GetTempPath(), "VV_Debug", "NTFS") + testSpaceRootSuffix, tag)
    {
        System.Diagnostics.Debug.Assert(testSpaceRootSuffix != null);

        Directory.CreateDirectory(m_TestSpaceRoot);
    }
    public NtfsFileSystemWrapper(string path, bool treatAsAbsolutePath, bool deleteContents, object? tag = null) :
        base(treatAsAbsolutePath ? path : Path.Combine(Path.GetTempPath(), "VV_Debug", "NTFS") + path, tag, deleteContents)
    {
        System.Diagnostics.Debug.Assert(path != null);

        Directory.CreateDirectory(m_TestSpaceRoot);
    }

    public override string ID => "NTFS";

    /// <summary>
    /// <see cref="WindowsFileSystemWrapperBase.Restart"/>
    /// </summary>
    /// <remarks>
    /// Restart is trivial in this case - it does nothing, there is no persisted state beyond file system itself.
    /// </remarks>
    public override void Restart()
    {
    }
}

public class PosixFileSystemWrapper : IFileSystemWrapper
{
    private Tmp_ContentLayer m_ContentLayer;

    public PosixFileSystemWrapper(Tmp_ContentLayer contentLayer)
    {
        m_ContentLayer = contentLayer;
    }

    public static PosixFileSystemWrapper Construct(Func<Tmp_ContentLayer> contentLayerBuilder)
    {
        return new PosixFileSystemWrapper(contentLayerBuilder());
    }

    public string ID => "POSIX";

    public string Root => m_ContentLayer.Root;
    public object? Tag => m_ContentLayer.Tag;
    public object? Inner => m_ContentLayer;

    /// <summary>
    /// <see cref="WindowsFileSystemWrapperBase.Restart"/>
    /// </summary>
    /// <remarks>
    /// Restart is trivial in this case - it does nothing, there is no persisted state beyond file system itself.
    /// </remarks>
    public void Restart()
    {
        m_ContentLayer.Restart();
    }

    public IHandle? CreateDirectory(string path, out ErrorCode errorCode)
    {
        string fullPath = GetFullPath(path);

        if (PosixPInvoke.mkdir(fullPath, (uint) PosixPInvoke.AccessMode.AllAccess) == 0)
        {
            errorCode = ErrorCode.Success;

            return new PosixFileDescriptor(IntPtr.Zero, fullPath);
        }

        errorCode = GetErrorCode();

        if (errorCode == ErrorCode.FileExists)
        {
            errorCode = ErrorCode.AlreadyExists;
        }

        if (errorCode == ErrorCode.FileNotFound)
        {
            if (CheckParentDirectoryExists(fullPath) == false)
            {
                errorCode = ErrorCode.PathNotFound;
            }
        }

        return null;
    }

    private static bool CheckParentDirectoryExists(string fullPath)
    {
        string parent = Path.GetDirectoryName(fullPath)!;

        return (PosixPInvoke.statx(parent, out PosixPInvoke.Statx _) == 0);
    }

    private string GetFullPath(string path)
    {
        return m_ContentLayer.Root + path;
    }

    public IHandle? CreateFile(string path, DesiredAccess access, DesiredShare share, CreationDisposition disposition, CreationOptions options, out ErrorCode errorCode)
    {
        PosixPInvoke.Statx stat = new();
        string fullPath = GetFullPath(path);

        bool existedAlready = (PosixPInvoke.statx(fullPath, out stat) == 0);
        PosixPInvoke.OpenFlags openFlags = GetFileFlags(access, disposition, existedAlready);
        PosixPInvoke.AccessMode accessMode = GetFileAccessMode(share, disposition, options);

        IntPtr payload = PosixPInvoke.open(fullPath, openFlags, accessMode);

        errorCode = ErrorCode.Success;

        if (disposition == CreationDisposition.CreateAlways || disposition == CreationDisposition.OpenAlways)
        {
            errorCode = existedAlready ? ErrorCode.AlreadyExists : ErrorCode.Success;
        }

        if (payload.ToInt64() == -1)        // Posix handle can be 0
        {
            errorCode = GetErrorCode();

            return null;
        }

        return new PosixFileDescriptor(payload, fullPath);
    }

    public static ErrorCode GetErrorCode()
    {
        return ConvertErrorCode((PosixPInvoke.IoResult) Marshal.GetLastWin32Error());
    }

    public static ErrorCode ConvertErrorCode(IoResult result)
    {
        return (ErrorCode) PosixPInvoke.OSErrorCodeToSystemErrorCode(result);
    }

    private PosixPInvoke.AccessMode GetFileAccessMode(DesiredShare share, CreationDisposition disposition, CreationOptions options)
    {
        return PosixPInvoke.AccessMode.AllAccess;
    }

    private PosixPInvoke.OpenFlags GetFileFlags(DesiredAccess access, CreationDisposition disposition, bool existedAlready)
    {
        bool wantsRead = ((access & (DesiredAccess.AnyContentRead | DesiredAccess.GenericRead)) != 0);
        bool wantsWrite = ((access & (DesiredAccess.WriteAttributes | DesiredAccess.GenericWrite)) != 0) | (disposition == CreationDisposition.CreateAlways && existedAlready) | (disposition == CreationDisposition.TruncateExisting);

        PosixPInvoke.OpenFlags flags;

        if (wantsRead)
        {
            flags = wantsWrite ? PosixPInvoke.OpenFlags.O_RDWR : PosixPInvoke.OpenFlags.O_RDONLY;
        }
        else
        {
            flags = wantsWrite ? PosixPInvoke.OpenFlags.O_WRONLY : PosixPInvoke.OpenFlags.None;
        }

        // TODO: The "CreateNew" handling is wrong -- I should be checking the file presence
        if ((disposition == CreationDisposition.CreateAlways) || (disposition == CreationDisposition.CreateNew) || (disposition == CreationDisposition.OpenAlways))
        {
            flags |= PosixPInvoke.OpenFlags.O_CREAT;
        }

        if ((disposition == CreationDisposition.CreateAlways) || (disposition == CreationDisposition.TruncateExisting))
        {
            flags |= PosixPInvoke.OpenFlags.O_TRUNC;
        }

        if (disposition == CreationDisposition.CreateNew)
        {
            flags |= PosixPInvoke.OpenFlags.O_EXCL;
        }

        return flags;
    }

    public IHandle? OpenDirectory(string path, out ErrorCode errorCode)
    {
        string fullPath = GetFullPath(path);
        IntPtr payload = PosixPInvoke.open(fullPath, PosixPInvoke.OpenFlags.O_DIRECTORY, PosixPInvoke.AccessMode.AllAccess);

        if (payload.ToInt64() == -1)        // Posix handle can be 0
        {
            errorCode = GetErrorCode();

            return null;
        }

        errorCode = ErrorCode.Success;

        return new PosixFileDescriptor(payload, fullPath);
    }

    public bool SetAttributes(string path, FileAttributes attributes, out ErrorCode result)
    {
        string fullPath = GetFullPath(path);

        if (PosixPInvoke.statx(fullPath, out PosixPInvoke.Statx stats) != 0)
        {
            result = (ErrorCode) PosixPInvoke.OSErrorCodeToSystemErrorCode((PosixPInvoke.IoResult) Marshal.GetLastWin32Error());

            if ((result == ErrorCode.FileNotFound) || (result == ErrorCode.InvalidParameter))
            {
                if (CheckParentDirectoryExists(fullPath) == false)
                {
                    result = ErrorCode.PathNotFound;
                }
            }

            return false;
        }

        uint effectiveMode = stats.stx_mode;

        if ((attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly)
        {
            effectiveMode &= ~((uint) (PosixPInvoke.AccessMode.S_IRWXU | PosixPInvoke.AccessMode.S_IRWXG | PosixPInvoke.AccessMode.S_IRWXO));
        }

        if (PosixPInvoke.chmod(fullPath, effectiveMode) != 0)
        {
            result = (ErrorCode) PosixPInvoke.OSErrorCodeToSystemErrorCode((PosixPInvoke.IoResult) Marshal.GetLastWin32Error());

            return false;
        }

        result = ErrorCode.Success;

        return true;
    }
    public bool GetAttributes(string path, out FileAttributes attributes, out ErrorCode result)
    {
        string fullPath = GetFullPath(path);

        attributes = 0;

        if (PosixPInvoke.statx(fullPath, out PosixPInvoke.Statx buf) != 0)
        {
            result = GetErrorCode();

            return false;
        }

        result = ErrorCode.Success;
        attributes = PosixPInvoke.StatToFileAttributes(ref buf);

        return true;
    }
    
    public bool DeleteFile(string path, out ErrorCode result)
    {
        string fullPath = GetFullPath(path);

        if (PosixPInvoke.unlink(fullPath) != 0)
        {
            result = (ErrorCode) PosixPInvoke.OSErrorCodeToSystemErrorCode((PosixPInvoke.IoResult) Marshal.GetLastSystemError());

            if (result == ErrorCode.FileNotFound)
            {
                string parent = Path.GetDirectoryName(fullPath)!;

                if (PosixPInvoke.statx(parent, out PosixPInvoke.Statx _) != 0)
                {
                    result = ErrorCode.PathNotFound;
                }
            }

            return false;
        }

        result = ErrorCode.Success;

        return true;
    }
    public bool DeleteDirectory(string path, out ErrorCode result)
    {
        string fullPath = GetFullPath(path);

        if (PosixPInvoke.rmdir(fullPath) == 0)
        {
            result = ErrorCode.Success;

            return true;
        }

        result = GetErrorCode();

        return false;
    }

    //protected void DeleteTestRoot()
    //{
    //    if (Directory.Exists(m_ContentLayer.Root))
    //    {
    //        DirectoryInfo info = new(m_ContentLayer.Root);

    //        if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
    //        {
    //            info.Delete();
    //        }
    //        else
    //        {
    //            try
    //            {
    //                foreach (var file in Directory.EnumerateFiles(m_ContentLayer.Root, String.Empty, SearchOption.AllDirectories))
    //                {
    //                    File.SetAttributes(file, FileAttributes.Normal);
    //                }
    //            }
    //            catch (DirectoryNotFoundException)
    //            {
    //            }

    //            Directory.Delete(m_ContentLayer.Root, true);
    //        }
    //    }
    //}

    protected int GetVolumeInformation(out string name)
    {
        System.Text.StringBuilder nameBuf = new(256), fsNameBuf = new(256);
        string rootName = m_ContentLayer.Root + "\\";

        if (NativeMethods.GetVolumeInformation(rootName, nameBuf, nameBuf.Capacity, out uint _, out _, out _, fsNameBuf, fsNameBuf.Capacity))
        {
            name = nameBuf.ToString();

            return 0;
        }

        name = "?";

        return Marshal.GetLastWin32Error();
    }
    public bool MoveFile(string path, string newPath, bool replaceIfExists, out ErrorCode errorCode)
    {
        string fullPath = GetFullPath(path);
        string fullNewPath = GetFullPath(newPath);

        if (PosixPInvoke.Rename(fullPath, fullNewPath, replaceIfExists ? RenameFlags.None : RenameFlags.RENAME_NOREPLACE) == 0)
        {
            errorCode = ErrorCode.Success;

            return true;
        }

        errorCode = GetErrorCode();

        return false;
    }

    protected bool m_DisposedValue;

    protected virtual void Dispose(bool disposing)
    {
        if (!m_DisposedValue)
        {
            if (disposing)
            {
                IDisposable? disposable = m_ContentLayer as IDisposable;

                if (disposable != null)
                {
                    disposable.Dispose();
                }
            }

            m_DisposedValue = true;
        }
    }

    ~PosixFileSystemWrapper()
    {
        // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        Dispose(disposing: false);
    }

    public void Dispose()
    {
        // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    public event IFileSystemWrapper.WrapperFailureDelegate WrapperFailure;

    protected void OnAdapterFailure(string message)
    {
        WrapperFailure?.Invoke($"Inner component failed: '{message}'");
    }

    public bool ExtendedAttributesSupported => true;

    public bool SetAttributesRequiresWrite => false;
}
