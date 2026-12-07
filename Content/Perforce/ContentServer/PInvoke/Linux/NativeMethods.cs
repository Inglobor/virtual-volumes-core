using Microsoft.Win32.SafeHandles;

using Perforce.P4;

using System.Diagnostics;
using System.Runtime.ConstrainedExecution;
using System.Runtime.InteropServices;
using System.Security;

namespace WW.VV.Content.Perforce.ContentServer.PInvoke.Linux
{
    public static class NativeMethodsLx
    {

        public struct T_NativeApi_Stat
        {
            public ulong st_dev;         /* dev_t     */
            public ulong st_ino;         /* ino_t     */
            public uint st_mode;
            public uint _padding_;
            public ulong st_nlink;       /* nlink_t   */
            public uint st_uid;         /* uid_t     */
            public uint st_gid;         /* gid_t     */
            public ulong st_rdev;        /* dev_t     */
            public long st_size;        /* off_t     */
            public long st_blksize;     /* blksize_t */
            public long st_blocks;      /* blkcnt_t  */
            public long st_atime_;      /* time_t    */
            public long st_mtime_;      /* time_t    */
            public long st_ctime_;      /* time_t    */
            public long st_atime_nsec;
            public long st_mtime_nsec;
            public long st_ctime_nsec;
        };

        [DllImport("libc")]
        public static extern int fsync(int handle);

        [DllImport("libc")]
        public static extern int stat(string path, ref T_NativeApi_Stat content);
        [DllImport("libc")]
        public static extern int fstat(IntPtr handle, ref T_NativeApi_Stat content);

        [DllImport("libc")]
        public static extern int open(string path, int oflag, int accessFlags);

        /// <summary>
        /// https://man7.org/linux/man-pages/man2/link.2.html
        /// </summary>
        [DllImport("libc")]
        public static extern int link(string oldPath, string newPath);

        /// <summary>
        /// https://man7.org/linux/man-pages/man2/unlink.2.html
        /// </summary>
        [DllImport("libc")]
        public static extern int unlink(string path);

        /// <summary>
        /// https://man7.org/linux/man-pages/man2/close.2.html
        /// </summary>
        [DllImport("libc")]
        public static extern int close(int handle);

        [Flags]
        public enum FileFlags
        {
            None = 0,
            O_RDONLY = 0,
            O_WRONLY = 1,
            O_RDWR = 2,
            O_ACCMODE = 3,
        }

        public enum IoResult : uint
        {
            SUCCESS = 0,
            ENOENT = 2,
            EIO = 5,

            EACCES = 13,
            EINVAL = 22,
            ENOTEMPTY = 39,
        };

        public enum SystemErrorCode
        {
            Success = 0,
            InvalidFunction = 1,
            FileNotFound = 2,
            PathNotFound = 3,
            AccessDenied = 5,
            InvalidHandle = 6,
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
                //SystemErrorCode.FileExists => STATUS_OBJECT_NAME_COLLISION,//return STATUS_OBJECT_NAME_EXISTS;
                //SystemErrorCode.InvalidParameter => STATUS_INVALID_PARAMETER,
                //SystemErrorCode.AlreadyExists => STATUS_OBJECT_NAME_COLLISION,
                //SystemErrorCode.NotSupported => STATUS_NOT_SUPPORTED,
                IoResult.ENOTEMPTY => SystemErrorCode.DirectoryNotEmpty,
                // SystemErrorCode.HandleEOF => IoResult.SUCCESS,
                // SystemErrorCode.EndOfFile => IoResult.SUCCESS,
                _ => HandleUndefinedTranslation(errorCode),
            });
        }

        private static SystemErrorCode HandleUndefinedTranslation(IoResult errorCode)
        {
            Debugger.Break();

            throw new NotImplementedException($"Error code '{errorCode}' has no translation to OS error code in place");
        }
    }

    public static class NativeMethodsMac
    {
        /// <summary>
        /// https://developer.apple.com/library/archive/documentation/System/Conceptual/ManPages_iPhoneOS/man2/fstat.2.html
        /// </summary>
        public struct T_NativeApi_Stat64
        {
            public int st_dev;         /* dev_t     */
            public ushort st_mode;
            public ushort st_nlink;       /* nlink_t   */
            public ulong st_ino;         /* ino_t     */
            public uint st_uid;         /* uid_t     */
            public uint st_gid;         /* gid_t     */
            public int st_rdev;        /* dev_t     */
            public long st_atime_;      /* time_t    */
            public long st_atime_nsec;      /* time_t    */
            public long st_mtime_;      /* time_t    */
            public long st_mtime_nsec;      /* time_t    */
            public long st_ctime_;      /* time_t    */
            public long st_ctime_nsec;      /* time_t    */
            public long st_birthtime_;      /* time_t    */
            public long st_birthtime_nsec;      /* time_t    */
            public long st_size;        /* off_t     */
            public long st_blocks;      /* blkcnt_t  */
            public int st_blksize;     /* blksize_t */

            public uint st_flags;     /* blksize_t */
            public uint st_gen;     /* blksize_t */
            public int st_lspare;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 2)]
            public long[] st_qspare;
        };

        [DllImport("libc")]
        public static extern int stat64(string path, ref T_NativeApi_Stat64 content);
        [DllImport("libc")]
        public static extern int fstat64(IntPtr handle, ref T_NativeApi_Stat64 content);
    }
}