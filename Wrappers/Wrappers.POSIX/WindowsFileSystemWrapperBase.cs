using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System.Runtime.InteropServices;

using WW.VV.Wrappers.Common;

namespace WW.VV.Wrappers.POSIX
{
    public abstract class WindowsFileSystemWrapperBase : IFileSystemWrapper
    {
        protected readonly string m_TestSpaceRoot;

        public string Root => m_TestSpaceRoot;

        public virtual string ID => "NTFS-base";

        public object? Tag { get; private set; }
        public virtual object? Inner => null;

        public ILogger Logger { get; init; }

        public WindowsFileSystemWrapperBase(string testSpaceRoot, object? tag = null, bool deleteContents = true, ILogger? logger = null)
        {
            Logger = logger ?? NullLogger.Instance;
            m_TestSpaceRoot = testSpaceRoot;

            if (deleteContents)
            {
                DeleteTestRoot();
            }

            Tag = tag;
        }

        public IHandle? CreateDirectory(string path, out ErrorCode errorCode)
        {
            string fullPath = GetFullPath(path);

            if (NativeMethods.CreateDirectory(fullPath, null) == false)
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();

                return null;
            }

            errorCode = ErrorCode.Success;

            return new PosixFileDescriptor(IntPtr.Zero, fullPath);
        }

        private string GetFullPath(string path)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                return m_TestSpaceRoot + path.Replace('/', '\\');
            }
            else
            {
                return m_TestSpaceRoot + path;
            }
        }

        public IHandle? CreateFile(string path, DesiredAccess access, DesiredShare share, CreationDisposition disposition, CreationOptions options, out ErrorCode errorCode)
        {
            string fullPath = GetFullPath(path);

            IntPtr payload = NativeMethods.CreateFile(fullPath, (NativeMethods.EFileAccess)access, (NativeMethods.EFileShare) share, IntPtr.Zero, (NativeMethods.ECreationDisposition) disposition, (NativeMethods.EFileAttributes) options, IntPtr.Zero);

            errorCode = ErrorCode.Success;

            if (disposition == CreationDisposition.CreateAlways || disposition == CreationDisposition.OpenAlways)
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();
            }

            if ((payload.ToInt64() == 0) || (payload.ToInt64() == -1))
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();

                return null;
            }

            return new PosixFileDescriptor(payload, fullPath);
        }

        public IHandle? OpenDirectory(string path, out ErrorCode errorCode)
        {
            string fullPath = GetFullPath(path);

            IntPtr payload = NativeMethods.CreateFile(fullPath, NativeMethods.EFileAccess.Synchronize, NativeMethods.EFileShare.Read, IntPtr.Zero, NativeMethods.ECreationDisposition.OpenExisting, NativeMethods.EFileAttributes.BackupSemantics, IntPtr.Zero);

            if ((payload.ToInt64() == 0) || (payload.ToInt64() == -1))
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();

                return null;
            }

            errorCode = ErrorCode.Success;

            return new PosixFileDescriptor(payload, fullPath);
        }
        public bool SetAttributes(string path, FileAttributes attributes, out ErrorCode result)
        {
            string fullPath = GetFullPath(path);
            
            if (NativeMethods.SetFileAttributes(fullPath, (uint)attributes))
            {
                result = ErrorCode.Success;

                return true;
            }

            result = (ErrorCode)Marshal.GetLastWin32Error();

            return false;
        }
        public bool GetAttributes(string path, out FileAttributes attributes, out ErrorCode result)
        {
            string fullPath = GetFullPath(path);
            uint rawAttributes = NativeMethods.GetFileAttributes(fullPath);

            if (rawAttributes != uint.MaxValue)
            {
                attributes = (FileAttributes)rawAttributes;
                result = ErrorCode.Success;

                return true;
            }

            result = (ErrorCode)Marshal.GetLastWin32Error();
            attributes = FileAttributes.Normal;

            return false;
        }
        public bool DeleteFile(string path, out ErrorCode result)
        {
            string fullPath = GetFullPath(path);

            if (NativeMethods.DeleteFile(fullPath) == false)
            {
                result = (ErrorCode)Marshal.GetLastWin32Error();

                return false;
            }

            result = ErrorCode.Success;

            return true;
        }
        public bool DeleteDirectory(string path, out ErrorCode result)
        {
            string fullPath = GetFullPath(path);

            if (NativeMethods.RemoveDirectory(fullPath) == false)
            {
                result = (ErrorCode)Marshal.GetLastWin32Error();

                return false;
            }

            result = ErrorCode.Success;

            return true;
        }

        protected void DeleteTestRoot()
        {
            if (Directory.Exists(m_TestSpaceRoot))
            {
                DirectoryInfo info = new(m_TestSpaceRoot);

                if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    info.Delete();
                }
                else
                {
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(m_TestSpaceRoot, String.Empty, SearchOption.AllDirectories))
                        {
                            File.SetAttributes(file, FileAttributes.Normal);
                        }
                    }
                    catch (DirectoryNotFoundException)
                    {
                    }

                    Directory.Delete(m_TestSpaceRoot, true);
                }
            }
        }

        protected int GetVolumeInformation(out string name)
        {
            System.Text.StringBuilder nameBuf = new(256), fsNameBuf = new(256);
            string rootName = m_TestSpaceRoot + "\\";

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

            if (NativeMethods.MoveFile(fullPath, fullNewPath) == false)
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();

                return false;
            }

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
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                m_DisposedValue = true;
            }
        }

        ~WindowsFileSystemWrapperBase()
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

        public abstract void Restart();


        public event IFileSystemWrapper.WrapperFailureDelegate WrapperFailure;

        protected void OnAdapterFailure(string message)
        {
            WrapperFailure?.Invoke($"Inner component failed: '{message}'");
        }

        public bool ExtendedAttributesSupported => true;

        public bool GetExtendedAttributeNames(string path, out List<string> attributes, out ErrorCode result)
        {
            throw new NotImplementedException();
        }

        public bool GetExtendedAttributeValue(string path, string attributeName, out string value, out ErrorCode result)
        {
            throw new NotImplementedException();
        }
    }

    public class WinApiContentAdapter: IDisposable, Tmp_ContentLayer
    {
        protected readonly string m_TestSpaceRoot;

        public string Root => m_TestSpaceRoot;

        public virtual string ID => "WinAPI";

        public ILogger Logger { get; init; }

        public object? Tag { get; private set; }

        public WinApiContentAdapter(string testSpaceSuffix, bool deleteContents = true, ILogger? logger = null, object? tag = null, bool treatAsAbsolutePath = false)
        {
            Logger = logger ?? NullLogger.Instance;
            m_TestSpaceRoot = treatAsAbsolutePath ? testSpaceSuffix : Path.Combine(Path.GetTempPath(), "VV_Debug", "WinAPI") + testSpaceSuffix;
            
            if (deleteContents)
            {
                DeleteTestRoot();
            }

            Directory.CreateDirectory(m_TestSpaceRoot);

            Tag = tag;
        }

        public IHandle? CreateDirectory(string path, out ErrorCode errorCode)
        {
            string fullPath = GetFullPath(path);

            if (NativeMethods.CreateDirectory(fullPath, null) == false)
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();

                return null;
            }

            errorCode = ErrorCode.Success;

            return new PosixFileDescriptor(IntPtr.Zero, fullPath);
        }

        private string GetFullPath(string path)
        {
            return m_TestSpaceRoot + path.Replace('/', '\\');
        }

        public IHandle? CreateFile(string path, DesiredAccess access, DesiredShare share, CreationDisposition disposition, CreationOptions options, out ErrorCode errorCode)
        {
            string fullPath = GetFullPath(path);

            IntPtr payload = NativeMethods.CreateFile(fullPath, (NativeMethods.EFileAccess)access, (NativeMethods.EFileShare)share, IntPtr.Zero, (NativeMethods.ECreationDisposition)disposition, (NativeMethods.EFileAttributes)options, IntPtr.Zero);

            errorCode = ErrorCode.Success;

            if (disposition == CreationDisposition.CreateAlways || disposition == CreationDisposition.OpenAlways)
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();
            }

            if ((payload.ToInt64() == 0) || (payload.ToInt64() == -1))
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();

                return null;
            }

            return new PosixFileDescriptor(payload, fullPath);
        }

        public IHandle? OpenDirectory(string path, out ErrorCode errorCode)
        {
            string fullPath = GetFullPath(path);

            IntPtr payload = NativeMethods.CreateFile(fullPath, NativeMethods.EFileAccess.Synchronize, NativeMethods.EFileShare.Read, IntPtr.Zero, NativeMethods.ECreationDisposition.OpenExisting, NativeMethods.EFileAttributes.BackupSemantics, IntPtr.Zero);

            if ((payload.ToInt64() == 0) || (payload.ToInt64() == -1))
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();

                return null;
            }

            errorCode = ErrorCode.Success;

            return new PosixFileDescriptor(payload, fullPath);
        }
        public bool SetAttributes(string path, FileAttributes attributes, out ErrorCode result)
        {
            string fullPath = GetFullPath(path);

            if (NativeMethods.SetFileAttributes(fullPath, (uint)attributes))
            {
                result = ErrorCode.Success;

                return true;
            }

            result = (ErrorCode)Marshal.GetLastWin32Error();

            return false;
        }
        public bool GetAttributes(string path, out FileAttributes attributes, out ErrorCode result)
        {
            string fullPath = GetFullPath(path);
            uint rawAttributes = NativeMethods.GetFileAttributes(fullPath);

            if (rawAttributes != uint.MaxValue)
            {
                attributes = (FileAttributes)rawAttributes;
                result = ErrorCode.Success;

                return true;
            }

            result = (ErrorCode)Marshal.GetLastWin32Error();
            attributes = FileAttributes.Normal;

            return false;
        }
        public bool DeleteFile(string path, out ErrorCode result)
        {
            string fullPath = GetFullPath(path);

            if (NativeMethods.DeleteFile(fullPath) == false)
            {
                result = (ErrorCode)Marshal.GetLastWin32Error();

                return false;
            }

            result = ErrorCode.Success;

            return true;
        }
        public bool DeleteDirectory(string path, out ErrorCode result)
        {
            string fullPath = GetFullPath(path);

            if (NativeMethods.RemoveDirectory(fullPath) == false)
            {
                result = (ErrorCode)Marshal.GetLastWin32Error();

                return false;
            }

            result = ErrorCode.Success;

            return true;
        }

        protected void DeleteTestRoot()
        {
            if (Directory.Exists(m_TestSpaceRoot))
            {
                DirectoryInfo info = new(m_TestSpaceRoot);

                if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    info.Delete();
                }
                else
                {
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(m_TestSpaceRoot, String.Empty, SearchOption.AllDirectories))
                        {
                            File.SetAttributes(file, FileAttributes.Normal);
                        }
                    }
                    catch (DirectoryNotFoundException)
                    {
                    }

                    Directory.Delete(m_TestSpaceRoot, true);
                }
            }
        }

        protected int GetVolumeInformation(out string name)
        {
            System.Text.StringBuilder nameBuf = new(256), fsNameBuf = new(256);
            string rootName = m_TestSpaceRoot + "\\";

            if (NativeMethods.GetVolumeInformation(rootName, nameBuf, nameBuf.Capacity, out uint _, out _, out _, fsNameBuf, fsNameBuf.Capacity))
            {
                name = nameBuf.ToString();

                return 0;
            }

            name = "?";

            return Marshal.GetLastWin32Error();
        }
        public bool MoveFile(string path, string newPath, out ErrorCode errorCode)
        {
            string fullPath = GetFullPath(path);
            string fullNewPath = GetFullPath(newPath);

            if (NativeMethods.MoveFile(fullPath, fullNewPath) == false)
            {
                errorCode = (ErrorCode)Marshal.GetLastWin32Error();

                return false;
            }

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
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                m_DisposedValue = true;
            }
        }

        ~WinApiContentAdapter()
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

        // public event IFileSystemWrapper.WrapperFailureDelegate WrapperFailure;

        //protected void OnAdapterFailure(string message)
        //{
        //    WrapperFailure?.Invoke($"Inner component failed: '{message}'");
        //}
        public void Restart()
        {
        }
    }
}