using System.Runtime.InteropServices.ComTypes;

namespace WW.VV.Core.APIs
{
    public struct VolumeObjectAllInformation
    {
        public uint Attributes { get; set; }
        public FILETIME CreationTime { get; set; }
        public FILETIME LastAccessTime { get; set; }
        public FILETIME LastWriteTime { get; set; }
        public uint FileSizeHigh { get; set; }
        public uint FileSizeLow { get; set; }

        public ulong FileSize
        {
            get
            {
                return ((((ulong) FileSizeHigh) << 32) | FileSizeLow);
            }
            set
            {
                FileSizeHigh = (uint)((value >> 32) & 0xffffffff);
                FileSizeLow = (uint)(value & 0xffffffff);
            }
        }

        public ulong AllocationSize { get; set; }

        /// <summary>
        /// Numeric file ID/index.
        /// </summary>
        public ulong Id { get; set; }

        public SecurityAttributes SecurityAttributes { get; set; }
    }

    
    [Flags]
    public enum PosixPermissions : UInt16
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

        Valid = 0x008000,      /* Used to denote the mask contains valid information */

        AllAccess = S_IRWXU | S_IRWXG | S_IRWXO,
        AllRead = S_IRUSR | S_IRGRP | S_IROTH,
        AllWrite = S_IWUSR | S_IWGRP | S_IWOTH,
        AllExec = S_IXUSR | S_IXGRP | S_IXOTH,
        DefaultDirectoryPermissions = AllAccess,
    };

    public struct SecurityAttributes
    {
        /// <summary>
        /// Defines traditional POSIX-compatible access permissions.
        /// </summary>
        public PosixPermissions TraditionalPermissions { get; set; }
        public ulong UserID { get; set; }
        public ulong GroupID { get; set; }

        // TODO: Fix this mess, should be 32-bit only!!
        public const uint InvalidID = uint.MaxValue;
        public const ulong InvalidID2 = ulong.MaxValue;
    }

    // public struct
}