using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Common.Native.Linux
{
    public static class PosixPInvoke
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Stat
        {
            public ulong st_dev;         /* dev_t     */
            public ulong st_ino;         /* ino_t     */
            public ulong st_nlink;       /* nlink_t   */

            public uint st_mode;
            public uint st_uid;         /* uid_t     */
            public uint st_gid;         /* gid_t     */
            public uint _padding_;

            public ulong st_rdev;        /* dev_t     */
            public long st_size;        /* off_t     */
            public long st_blksize;     /* blksize_t */
            public long st_blocks;      /* blkcnt_t  */

            public Timespec st_atim;
            public Timespec st_mtim;
            public Timespec st_ctim;

            public long __unused0;
            public long __unused1;
            public long __unused2;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Timespec
        {
            public long tv_sec;
            public long tv_nsec;
        }

        const int AT_FDCWD = -100;
        const int AT_EMPTY_PATH = 0x1000;
        const int AT_SYMLINK_NOFOLLOW = 0x100;

        public enum AtFlags : int
        {
            AT_FDCWD = -100,
            AT_EMPTY_PATH = 0x1000,
            AT_SYMLINK_NOFOLLOW = 0x100,
        }

        const uint STATX_BASIC_STATS = 0x000007ff;

        [StructLayout(LayoutKind.Sequential)]
        public struct Statx
        {
            public uint stx_mask;
            public uint stx_blksize;
            public ulong stx_attributes;
            public uint stx_nlink;
            public uint stx_uid;
            public uint stx_gid;
            public ushort stx_mode;
            public ushort __spare0;

            public ulong stx_ino;
            public ulong stx_size;
            public ulong stx_blocks;
            public ulong stx_attributes_mask;

            public StatxTimestamp stx_atime;
            public StatxTimestamp stx_btime;
            public StatxTimestamp stx_ctime;
            public StatxTimestamp stx_mtime;

            public uint stx_rdev_major;
            public uint stx_rdev_minor;
            public uint stx_dev_major;
            public uint stx_dev_minor;

            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 14)]
            public uint[] __spare;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct StatxTimestamp
        {
            public long tv_sec;
            public uint tv_nsec;
            public int __reserved;
        }

        [DllImport("libc", SetLastError = true)]
        public static extern int statx(int dirfd, string? pathname, int flags, uint mask, out Statx buf);

        public static int statx(string pathname, out Statx buf)
        {
            return statx(AT_FDCWD, pathname, AT_SYMLINK_NOFOLLOW, STATX_BASIC_STATS, out buf);
        }
        public static int statx(IntPtr fd, out Statx buf)
        {
            return statx(fd.ToInt32(), String.Empty, AT_EMPTY_PATH, STATX_BASIC_STATS, out buf);
        }

        [DllImport("libc", SetLastError = true)]
        public static extern int chmod(string path, uint mode);

        [DllImport("libc", SetLastError = true)]
        public static extern int fchmod(IntPtr fd, uint mode);

        public static int GetFileLengthByHandle(IntPtr fd, out ulong length)
        {
            int result = statx(fd.ToInt32(), out Statx buf);

            length = buf.stx_size;

            return result;
        }

        [DllImport("libc", SetLastError = true)]
        public static extern int fsync(int handle);

        /// <summary>
        /// Avoid this, use statx instead!
        /// </summary>
        [DllImport("libc", SetLastError = true)]
        public static extern int stat(string path, out Stat content);

        [DllImport("libc", SetLastError = true)]
        public static extern int fstat(IntPtr handle, ref Stat content);

        [DllImport("libc", SetLastError = true)]
        public static extern int open(string path, OpenFlags oflag, AccessMode accessFlags);

        [DllImport("libc", SetLastError = true)]
        public static extern long lseek(nint handle, long offset, int method);

        // ssize_t read(int fd, void *buf, size_t count);
        [DllImport("libc", SetLastError = true, EntryPoint = "read")]
        // public static extern long read(nint handle, IntPtr buffer, ulong count);
        public static extern long read(nint handle, byte[] buffer, ulong count);

        // ssize_t write(int fd, const void *buf, size_t count);
        [DllImport("libc", SetLastError = true, EntryPoint = "write")]
        // public static extern IntPtr write(int fd, IntPtr buffer, UIntPtr count);
        public static extern long write(nint handle, byte[] buffer, ulong count);

        [DllImport("libc", SetLastError = true)]
        public static extern int truncate(string path, long length);
        [DllImport("libc", SetLastError = true)]
        public static extern int ftruncate(IntPtr fd, long length);

        /// <summary>
        /// https://man7.org/linux/man-pages/man2/link.2.html
        /// </summary>
        [DllImport("libc", SetLastError = true)]
        public static extern int link(string oldPath, string newPath);

        /// <summary>
        /// https://man7.org/linux/man-pages/man2/unlink.2.html
        /// </summary>
        [DllImport("libc", SetLastError = true)]
        public static extern int unlink(string path);
        
        [DllImport("libc", SetLastError = true)]
        public static extern int rmdir(string path);

        /// <summary>
        /// https://man7.org/linux/man-pages/man2/close.2.html
        /// </summary>
        [DllImport("libc", SetLastError = true)]
        public static extern int close(nint handle);

        [DllImport("libc", SetLastError = true)]
        public static extern int mkdir(string path, uint mode);

        [DllImport("libc", SetLastError = true, EntryPoint = "renameat")]
        public static extern int renameat(int oldDirFd, string oldPath, int newDirFd, string newPath);

        [DllImport("libc", SetLastError = true, EntryPoint = "renameat2")]
        public static extern int renameat2(int oldDirFd, string oldPath, int newDirFd, string newPath, RenameFlags flags);

        public static int Rename(string oldPath, string newPath, RenameFlags flags)
        {
            if (OperatingSystem.IsMacOS() == false)
            {
                return renameat2(0, oldPath, 0, newPath, flags);
            }
            else
            {
                if ((flags & RenameFlags.RENAME_NOREPLACE) == 0)
                {
                    return renameat(0, oldPath, 0, newPath);
                }

                if (link(oldPath, newPath) != 0)
                {
                    return -1;
                }

                return unlink(oldPath);
            }
        }

        [DllImport("libc", SetLastError = true, EntryPoint = "utimensat")]
        public static extern int utimensat(nint dirfd, string pathname, Timespec[] times, int flags);

        [DllImport("libc", SetLastError = true, EntryPoint = "futimens")]
        public static extern int futimens(nint fd, Timespec[] times);

        [DllImport("libc", SetLastError = true)]
        public static extern long listxattr(string path, byte[]? list, ulong size);

        [DllImport("libc", SetLastError = true)]
        public static extern long getxattr(string path, string name, byte[] value, ulong size);

        [DllImport("libc", SetLastError = true)]
        public static extern int setxattr(string path, string name, byte[] value, ulong size, XattrFlags flags);

        [DllImport("libc", SetLastError = true)]
        public static extern int removexattr(string path, string name);

        [DllImport("libc", SetLastError = true)]
        public static extern long flistxattr(nint fd, byte[]? list, ulong size);

        [DllImport("libc", SetLastError = true)]
        public static extern long fgetxattr(nint fd, string name, byte[]? value, ulong size);

        [DllImport("libc", SetLastError = true)]
        public static extern int fsetxattr(nint fd, string name, byte[] value, ulong size, XattrFlags flags);

        [DllImport("libc", SetLastError = true)]
        public static extern int fremovexattr(nint fd, string name);

        [Flags]
        public enum XattrFlags : int
        {
            XATTR_CREATE_OR_REPLACE = 0,
            XATTR_CREATE = 0x1, // fail if attribute exists
            XATTR_REPLACE = 0x2  // fail if attribute does NOT exist
        }

        public static IoResult ListXattrs(nint handle, out IEnumerable<string>? names)
        {
            names = default;

            while (true)
            {
                long size = flistxattr(handle, null, 0);

                if (size < 0)
                {
                    return (IoResult) Marshal.GetLastSystemError();
                }

                if (size == 0)
                {
                    names = Array.Empty<string>();

                    return IoResult.SUCCESS;
                }

                var buffer = new byte[size];

                size = flistxattr(handle, buffer, (ulong) buffer.Length);

                if (size < 0)
                {
                    IoResult result = (IoResult) Marshal.GetLastSystemError();

                    if (result == IoResult.ERANGE)
                    {
                        continue;
                    }

                    return result;
                }

                names = Encoding.UTF8.GetString(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);

                return IoResult.SUCCESS;
            }
        }

        public static IoResult GetXattr(nint handle, string name, out byte[]? value)
        {
            value = default;

            while (true)
            {
                long size = fgetxattr(handle, name, null, 0);

                if (size < 0)
                {
                    return (IoResult) Marshal.GetLastSystemError();
                }

                if (size == 0)
                {
                    value = Array.Empty<byte>();

                    return IoResult.SUCCESS;
                }

                var buffer = new byte[size];

                size = fgetxattr(handle, name, buffer, (ulong) buffer.Length);

                if (size < 0)
                {
                    IoResult result = (IoResult) Marshal.GetLastSystemError();

                    if (result == IoResult.ERANGE)
                    {
                        continue;
                    }

                    return result;
                }

                value = buffer;

                return IoResult.SUCCESS;
            }
        }

        public static IoResult SetXattr(nint handle, string name, byte[] value, XattrFlags flags = XattrFlags.XATTR_CREATE_OR_REPLACE)
        {
            int rc = fsetxattr(handle, name, value, (ulong) value.Length, flags);

            return (rc == 0) ? IoResult.SUCCESS : (IoResult) Marshal.GetLastSystemError();
        }

        public static IoResult RemoveXattr(nint handle, string name)
        {
            int rc = fremovexattr(handle, name);

            return (rc == 0) ? IoResult.SUCCESS : (IoResult) Marshal.GetLastSystemError();
        }

        public const long UTIME_NOW = (1L << 30) - 1;
        public const long UTIME_OMIT = (1L << 30) - 2;

        [Flags]
        public enum RenameFlags : uint
        {
            None = 0,
            // Only create the target if it does not already exist
            RENAME_NOREPLACE = 1,
            // Atomically exchange oldpath and newpath
            RENAME_EXCHANGE = 2,
            // Whiteout support (used by overlayfs)
            RENAME_WHITEOUT = 4
        }

        [Flags]
        public enum OpenFlags: int
        {
            None = 0,
            O_RDONLY = 0,
            O_WRONLY = 1,
            O_RDWR = 2,
            O_ACCMODE = 3,

            O_CREAT = 0x40,        // 64
            O_EXCL = 0x80,        // 128
            O_NOCTTY = 0x100,       // 256
            O_TRUNC = 0x200,       // 512
            O_APPEND = 0x400,       // 1024
            O_NONBLOCK = 0x800,       // 2048

            O_DSYNC = 0x1000,      // 4096
            O_RSYNC = 0x8000,      // 32768
            O_SYNC = 0x10000,     // 65536

            O_DIRECTORY = 0x20000,     // 131072
            O_NOFOLLOW = 0x40000,     // 262144

            O_CLOEXEC = 0x80000,     // 524288

            O_TMPFILE = 0x1000000,    // 16777216
        }

        [Flags]
        public enum AccessMode : int
        {
            S_IRWXU = 0x00001C0,    /* RWX mask for owner */
            S_IRUSR = 0x000100,     /* R for owner */
            S_IWUSR = 0x000080,    /* W for owner */
            S_IXUSR = 0x000040,    /* X for owner */

            S_IRWXG = 0x0000038,    /* RWX mask for group */
            S_IRGRP = 0x0000020,    /* R for group */
            S_IWGRP = 0x0000010,    /* W for group */
            S_IXGRP = 0x000008,    /* X for group */

            S_IRWXO = 0x000007,   /* RWX mask for other */
            S_IROTH = 0x000004,    /* R for other */
            S_IWOTH = 0x000002,    /* W for other */
            S_IXOTH = 0x000001,    /* X for other */

            S_ISUID = 0x000800,    /* set user id on execution */
            S_ISGID = 0x000400,    /* set group id on execution */
            S_ISVTX = 0x000200,    /* save swapped text even after use */

            AllAccess = S_IRWXU | S_IRWXG | S_IRWXO,

            S_IFSOCK = 0xC000,   // socket
            S_IFLNK =  0xA000,   // symbolic link
            S_IFREG = 0x8000,   // regular file
            S_IFBLK = 0x6000,   // block device
            S_IFDIR = 0x4000,   // directory
            S_IFCHR = 0x2000,   // character device
            S_IFIFO = 0x1000,
        };

        public enum IoResult : uint
        {
            SUCCESS = 0,
            ENOENT = 2,
            EIO = 5,
            EBADF = 9,
            EACCES = 13,
            EFAULT = 14,
            EEXIST = 17,
            ENOTDIR = 20,
            EISDIR = 21,
            EINVAL = 22,
            ERANGE = 34,
            ENOTEMPTY_2 = 39,
            ENODATA = 61,
            ENOTEMPTY = 90,
            EOPNOTSUPP = 95
        };

        public enum SystemErrorCode
        {
            Success = 0,
            InvalidFunction = 1,   // Wrong, "Not permitted"
            FileNotFound = 2,
            PathNotFound = 3,   // Wrong
            AccessDenied = 5,   // Wrong
            InvalidHandle = 6,
            BadFileDescriptor = 9,  // This is probably correct value for "6" above, "Invalid handle"
            WriteFault = 29,
            ReadFault = 30,
            SharingViolation = 32,
            HandleEOF = 38,
            NotSupported = 50,
            FileExists = 80,
            InvalidParameter = 87,
            DirectoryNotEmpty = 145,
            AlreadyExists = 183,
            //EndOfFile = 184,
        }

        public static SystemErrorCode OSErrorCodeToSystemErrorCode(IoResult errorCode)
        {
            return (errorCode switch
            {
                IoResult.SUCCESS => SystemErrorCode.Success,
                // SystemErrorCode.InvalidFunction => STATUS_ILLEGAL_FUNCTION,
                IoResult.ENOENT => SystemErrorCode.FileNotFound,
                // SystemErrorCode.PathNotFound => IoResult.ENOENT,
                IoResult.EACCES => SystemErrorCode.AccessDenied,
                //SystemErrorCode.InvalidHandle => STATUS_INVALID_HANDLE,
                //SystemErrorCode.WriteFault => unchecked((int)0x8007001D),
                IoResult.EIO => SystemErrorCode.ReadFault,
                //SystemErrorCode.SharingViolation => STATUS_SHARING_VIOLATION,
                IoResult.EEXIST => SystemErrorCode.FileExists,
                //SystemErrorCode.InvalidParameter => STATUS_INVALID_PARAMETER,
                //SystemErrorCode.AlreadyExists => STATUS_OBJECT_NAME_COLLISION,
                //SystemErrorCode.NotSupported => STATUS_NOT_SUPPORTED,
                IoResult.EFAULT => SystemErrorCode.InvalidParameter,
                IoResult.ENOTDIR => SystemErrorCode.InvalidParameter, //?
                IoResult.EISDIR => SystemErrorCode.InvalidParameter,    // ?
                IoResult.ENOTEMPTY => SystemErrorCode.DirectoryNotEmpty,
                IoResult.ENOTEMPTY_2 => SystemErrorCode.DirectoryNotEmpty,
                IoResult.ENODATA => SystemErrorCode.FileNotFound,
                IoResult.EINVAL => SystemErrorCode.InvalidParameter,
                IoResult.EBADF => SystemErrorCode.InvalidHandle,
                IoResult.EOPNOTSUPP => SystemErrorCode.NotSupported,
                // SystemErrorCode.HandleEOF => IoResult.SUCCESS,
                // SystemErrorCode.EndOfFile => IoResult.SUCCESS,
                _ => HandleUndefinedTranslation(errorCode),
            });
        }

        public static FileAttributes StatToFileAttributes(ref PosixPInvoke.Statx buf)
        {
            FileAttributes attributes = 0;

            // Check what is in attributes
            if ((buf.stx_mode & (uint) PosixPInvoke.AccessMode.S_IFDIR) == (uint) PosixPInvoke.AccessMode.S_IFDIR)
            {
                attributes |= FileAttributes.Directory;
            }

            if ((buf.stx_mode & (uint) PosixPInvoke.AccessMode.S_IRUSR) == (uint) PosixPInvoke.AccessMode.S_IRUSR)
            {
                if ((buf.stx_mode & (uint) PosixPInvoke.AccessMode.S_IWUSR) == 0)
                {
                    attributes |= FileAttributes.ReadOnly;
                }
            }

            // if ((buf.stx_attributes & ) != 0)

            if (attributes == 0)
            {
                attributes = FileAttributes.Normal;
            }

            return attributes;
        }

        private static SystemErrorCode HandleUndefinedTranslation(IoResult errorCode)
        {
            Debugger.Break();

            throw new NotImplementedException($"Error code '{errorCode}' has no translation to OS error code in place");
        }

        public static Timespec ToTimespec(DateTime dt)
        {
            // Ensure UTC — POSIX timestamps are always UTC-based
            dt = dt.ToUniversalTime();

            // Unix epoch
            DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            long ticks = dt.Ticks - epoch.Ticks;

            // 1 tick = 100 ns
            long seconds = ticks / TimeSpan.TicksPerSecond;
            long nanoseconds = (ticks % TimeSpan.TicksPerSecond) * 100;

            return new Timespec
            {
                tv_sec = seconds,
                tv_nsec = nanoseconds
            };
        }
        public static DateTime ToDateTime(StatxTimestamp dt)
        {
            long ticks = dt.tv_sec * TimeSpan.TicksPerSecond + (dt.tv_nsec / 100) + DateTime.UnixEpoch.Ticks;

            return new DateTime(ticks, DateTimeKind.Utc);
        }
    }
}
