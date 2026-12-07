using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System;
using System.Runtime.InteropServices;

using WW.VV.Wrappers.Common;

namespace WW.VV.Wrappers.NTFS;

public class DotNetFileSystemWrapper : IFileSystemWrapper
{
    private Tmp_ContentLayer m_ContentLayer;

    public DotNetFileSystemWrapper(Tmp_ContentLayer contentLayer, ILogger? logger = null)
    {
        m_ContentLayer = contentLayer;
        Logger = logger ?? NullLogger.Instance;
    }

    public static DotNetFileSystemWrapper Construct(Func<Tmp_ContentLayer> contentLayerBuilder, ILogger? logger = null)
    {
        return new DotNetFileSystemWrapper(contentLayerBuilder(), logger);
    }

    public string ID => "NTFS";

    public string Root => m_ContentLayer.Root;
    public object? Tag => m_ContentLayer.Tag;

    public ILogger Logger { get; init; }

    public object Inner => m_ContentLayer;

    //public DotNetFileSystemWrapperBase(string testSpaceRoot, object? tag = null, bool deleteContents = true, ILogger? logger = null)
    //{
    //    m_TestSpaceRoot = testSpaceRoot;

    //    if (deleteContents)
    //    {
    //        DeleteTestRoot();
    //    }

    //    Tag = tag;
    //}

    public IHandle? CreateDirectory(string path, out ErrorCode errorCode)
    {
        string fullPath = GetFullPath(path);
        string parent = Path.GetDirectoryName(fullPath)!;

        try
        {
            if (Directory.Exists(parent) == false)
            {
                errorCode = ErrorCode.PathNotFound;

                return null;
            }

            if (Directory.Exists(fullPath))
            {
                errorCode = ErrorCode.AlreadyExists;

                return null;
            }

            Directory.CreateDirectory(fullPath);
        }
        catch (Exception)
        {
            errorCode = (ErrorCode)Marshal.GetLastWin32Error();

            return null;
        }

        errorCode = ErrorCode.Success;

        return new DotNetDirHandle(null, fullPath);
    }

    private string GetFullPath(string path)
    {
        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            return Root + path.Replace('/', '\\');
        }
        else
        {
            return Root + path;
        }
    }

    public IHandle? CreateFile(string path, DesiredAccess access, DesiredShare share, CreationDisposition disposition, CreationOptions options, out ErrorCode errorCode)
    {
        if (options.HasFlag(CreationOptions.BackupSemantics))
        {
            errorCode = ErrorCode.Success;

            return new DotNetDirHandle(null, GetFullPath(path));
        }
        else
        {
            return CreateFile_OpenFileHandle(path, access, share, disposition, options, out errorCode);
        }
    }

    private IHandle? CreateFile_OpenFileHandle(string path, DesiredAccess access, DesiredShare share, CreationDisposition disposition, CreationOptions options, out ErrorCode errorCode)
    {
        string fullPath = GetFullPath(path);
        bool preExisting = File.Exists(fullPath);

        try
        {
            if ((disposition == CreationDisposition.CreateNew) && (preExisting))
            {
                errorCode = ErrorCode.FileExists;

                return null;
            }

            Microsoft.Win32.SafeHandles.SafeFileHandle payload = File.OpenHandle(fullPath, access: ApiAccessToDotNetAccess(access, (FileMode)disposition), share: (FileShare)share, mode: (FileMode)disposition, options: ApiOptionsToDotNetOptions(options));

            errorCode = ErrorCode.Success;

            if (disposition == CreationDisposition.CreateAlways || disposition == CreationDisposition.OpenAlways)
            {
                if (preExisting)
                {
                    errorCode = ErrorCode.AlreadyExists;
                }
            }

            if ((payload.DangerousGetHandle().ToInt64() == 0) || (payload.DangerousGetHandle().ToInt64() == -1))
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();

                return null;
            }

            return new DotNetHandle(payload, fullPath);
        }
        catch (UnauthorizedAccessException)
        {
            errorCode = ErrorCode.AccessDenied;

            return null;
        }
        catch (ArgumentException  error)
        {
            if (error.Message.Contains("Combining "))
            {
                errorCode = ErrorCode.InvalidParameter;
            }
            else
            {
                errorCode = ErrorCode.InvalidParameter;
            }

            return null;
        }
        catch (FileNotFoundException)
        {
            errorCode = ErrorCode.FileNotFound;

            return null;
        }
        catch (DirectoryNotFoundException)
        {
            errorCode = ErrorCode.PathNotFound;

            return null;
        }
        catch (IOException error)
        {
            // TODO: ErrorNo!
            if (Environment.OSVersion.Platform == PlatformID.Unix && error.HResult == 17)
            {
                errorCode = (disposition == CreationDisposition.CreateNew) ? ErrorCode.FileExists : ErrorCode.AlreadyExists;
            }
            else if (error.Message.Contains("already exists."))
            {
                errorCode = (disposition == CreationDisposition.CreateNew) ? ErrorCode.FileExists : ErrorCode.AlreadyExists;
            }
            else
            {
                errorCode = ErrorCode.InvalidFunction;
            }

            return null;
        }
    }

    private static FileOptions ApiOptionsToDotNetOptions(CreationOptions options)
    {
        FileOptions converted = 0;

        if (options.HasFlag(CreationOptions.Normal))
        {
            converted |= FileOptions.None;
        }

        if (options.HasFlag(CreationOptions.BackupSemantics))
        {
            // converted |= FileOptions.;
        }

        if (options.HasFlag(CreationOptions.DeleteOnClose))
        {
            converted |= FileOptions.DeleteOnClose;
        }

        return converted;
    }

    private static FileAccess ApiAccessToDotNetAccess(DesiredAccess access, FileMode disposition)
    {
        FileAccess convertedAccess = 0;

        if (
            access.HasFlag(DesiredAccess.Read)||
            access.HasFlag(DesiredAccess.ReadData)||
            access.HasFlag(DesiredAccess.ReadControl)||
            access.HasFlag(DesiredAccess.ReadAttributes)||
            access.HasFlag(DesiredAccess.ReadEA)||
            access.HasFlag(DesiredAccess.Traverse) ||
            access.HasFlag(DesiredAccess.WriteAttributes))  // DotNet does not recognize "write attributes" as write apparently, and fails to grant _write_ access for it when file is read-only
        {
            convertedAccess |= FileAccess.Read;
        }

        if (access.HasFlag(DesiredAccess.GenericWrite))
        {
            convertedAccess |= FileAccess.Write;
        }

        //if (
        //    access.HasFlag(DesiredAccess.Delete))
        //{
        //    convertedAccess |= FileAccess.Write;
        //}

        if (disposition == FileMode.Create ||
            disposition == FileMode.CreateNew /* ||
            disposition == FileMode.Truncate */ )
        {
            // TODO: This is a bit of a hack, DotNet API seems to require this while WinAPI does not.
            convertedAccess |= FileAccess.Write;
        }

        if (disposition == FileMode.Open && convertedAccess == 0)
        {
            convertedAccess = FileAccess.Read;
        }

        return convertedAccess;
    }

    public IHandle? OpenDirectory(string path, out ErrorCode errorCode)
    {
        string fullPath = GetFullPath(path);

        errorCode = ErrorCode.Success;

        return new DotNetDirHandle(null, GetFullPath(path));

        //IntPtr payload = NativeMethods.CreateFile(fullPath, NativeMethods.EFileAccess.Synchronize, NativeMethods.EFileShare.Read, IntPtr.Zero, NativeMethods.ECreationDisposition.OpenExisting, NativeMethods.EFileAttributes.BackupSemantics, IntPtr.Zero);

        //if ((payload.ToInt64() == 0) || (payload.ToInt64() == -1))
        //{
        //    errorCode = (ErrorCode)Marshal.GetLastWin32Error();

        //    return null;
        //}

        //errorCode = ErrorCode.Success;

        //return new NtfsHandle(payload, fullPath);
    }
    public bool SetAttributes(string path, FileAttributes attributes, out ErrorCode result)
    {
        FileSystemInfo info;

        if (File.Exists(path))
        {
            info = new FileInfo(path);
        }
        else if (Directory.Exists(path))
        {
            info = new DirectoryInfo(path);
        }
        else
        {
            if (Directory.GetParent(path)?.Exists == true)
            {
                result = ErrorCode.FileNotFound;
            }
            else
            {
                result = ErrorCode.PathNotFound;
            }

            return false;
        }

        info.Attributes = attributes;
        result = ErrorCode.Success;

        return true;
    }
    public bool GetAttributes(string path, out FileAttributes attributes, out ErrorCode result)
    {
        string fullPath = GetFullPath(path);
        FileSystemInfo info;

        if (File.Exists(fullPath))
        {
            info = new FileInfo(fullPath);
        }
        else if (Directory.Exists(fullPath))
        {
            info = new DirectoryInfo(fullPath);
        }
        else
        {
            if (Directory.GetParent(fullPath)?.Exists == true)
            {
                result = ErrorCode.FileNotFound;
            }
            else
            {
                result = ErrorCode.PathNotFound;
            }

            attributes = (FileAttributes) int.MaxValue;

            return false;
        }

        attributes = info.Attributes;
        result = ErrorCode.Success;

        return true;
    }
    public bool DeleteFile(string path, out ErrorCode result)
    {
        string fullPath = GetFullPath(path);
        FileInfo info = new(fullPath);

        if (info.Exists == false)
        {
            if (Directory.Exists(info.DirectoryName))
            {
                result = ErrorCode.FileNotFound;
            }
            else
            {
                result = ErrorCode.PathNotFound;
            }

            return false;
        }

        try
        {
            info.Delete();
            result = ErrorCode.Success;

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            result = ErrorCode.AccessDenied;

            return false;
        }
    }
    public bool DeleteDirectory(string path, out ErrorCode result)
    {
        string fullPath = GetFullPath(path);
        DirectoryInfo info = new(fullPath);

        if (info.Exists == false)
        {
            if (Directory.Exists(info.Parent?.FullName))
            {
                result = ErrorCode.FileNotFound;
            }
            else
            {
                result = ErrorCode.PathNotFound;
            }

            return false;
        }

        try
        {
            info.Delete();
            result = ErrorCode.Success;

            return true;
        }
        catch (IOException error)
        {
            // TODO: ErrNo!
            if (Environment.OSVersion.Platform == PlatformID.Unix && error.HResult  == 0x27)
            {
                result = ErrorCode.DirectoryNotEmpty;
            }
            else if (Environment.OSVersion.Platform == PlatformID.Win32NT && (uint) error.HResult == 0x80070091)
            {
                result = ErrorCode.DirectoryNotEmpty;
            }
            else
            {
                result = ErrorCode.InvalidParameter;
            }
        }

        return false;
    }

    protected void DeleteTestRoot()
    {
        if (Directory.Exists(Root))
        {
            DirectoryInfo info = new(Root);

            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                info.Delete();
            }
            else
            {
                try
                {
                    foreach (var file in Directory.EnumerateFiles(Root, String.Empty, SearchOption.AllDirectories))
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }
                }
                catch (DirectoryNotFoundException)
                {
                }

                Directory.Delete(Root, true);
            }
        }
    }

    protected int GetVolumeInformation(out string name)
    {
        System.Text.StringBuilder nameBuf = new(256), fsNameBuf = new(256);
        string rootName = Root + "\\";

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

        FileInfo fileInfo = new(fullPath);

        fileInfo.MoveTo(fullNewPath, replaceIfExists);
        errorCode = ErrorCode.Success;

        return true;
    }

    protected bool m_DisposedValue;

    protected virtual void Dispose(bool disposing)
    {
        if (!m_DisposedValue)
        {
            if (disposing)
            {
                // TODO: dispose managed state (managed objects)
                (m_ContentLayer as IDisposable)?.Dispose();
            }

            // TODO: free unmanaged resources (unmanaged objects) and override finalizer
            // TODO: set large fields to null
            m_DisposedValue = true;
        }
    }

    ~DotNetFileSystemWrapper()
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

    public void Restart()
    {
        // Do nothing here?
        m_ContentLayer.Restart();
    }

    public event IFileSystemWrapper.WrapperFailureDelegate WrapperFailure;

    protected void OnAdapterFailure(string message)
    {
        WrapperFailure?.Invoke($"Inner component failed: '{message}'");
    }


    public bool ExtendedAttributesSupported => false;

    public bool GetExtendedAttributeNames(string path, out List<string> attributes, out ErrorCode result)
    {
        throw new NotImplementedException();
    }

    public bool GetExtendedAttributeValue(string path, string attributeName, out string value, out ErrorCode result)
    {
        throw new NotImplementedException();
    }
}