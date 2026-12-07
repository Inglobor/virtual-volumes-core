using System.Runtime.ConstrainedExecution;
using System.Runtime.InteropServices;
using System.Security;

namespace WW.VV.Content.Perforce.ContentServer.PInvoke.Windows
{
    public static class NativeMethods2
    {

        public enum FileInformationClass : int
        {
            FileBasicInfo = 0,
            FileStandardInfo = 1,
            FileNameInfo = 2,
            FileRenameInfo = 3,
            FileDispositionInfo = 4,
            FileAllocationInfo = 5,
            FileEndOfFileInfo = 6,
            FileStreamInfo = 7,
            FileCompressionInfo = 8,
            FileAttributeTagInfo = 9,
            FileIdBothDirectoryInfo = 10, // 0xA
            FileIdBothDirectoryRestartInfo = 11, // 0xB
            FileIoPriorityHintInfo = 12, // 0xC
            FileRemoteProtocolInfo = 13, // 0xD
            FileFullDirectoryInfo = 14, // 0xE
            FileFullDirectoryRestartInfo = 15, // 0xF
            FileStorageInfo = 16, // 0x10
            FileAlignmentInfo = 17, // 0x11
            FileIdInfo = 18, // 0x12
            FileIdExtdDirectoryInfo = 19, // 0x13
            FileIdExtdDirectoryRestartInfo = 20, // 0x14
        }
        [StructLayout(LayoutKind.Sequential/*, CharSet= CharSet.Auto*/)]
        internal struct FILE_BASIC_INFO
        {
            public Int64 CreationTime;
            public Int64 LastAccessTime;
            public Int64 LastWriteTime;
            public Int64 ChangeTime;
            public UInt32 FileAttributes;
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct FILE_DISPOSITION_INFO
        {
            public bool DeleteFile;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct FILE_RENAME_INFO
        {
            //
            // Summary:
            //     TRUE to replace the file; otherwise, FALSE.
            //[FieldOffset(0)]
            public bool ReplaceIfExists;

            //
            // Summary:
            //     A handle to the root directory in which the file to be renamed is located.
            //[FieldOffset(4)]
            public IntPtr RootDirectory;

            ////
            //// Summary:
            ////     The size of FileName in bytes.
            //[FieldOffset(12)]
            public uint FileNameLength;

            ////
            //// Summary:
            ////     The new file name.
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 4096)]
            //[FieldOffset(16)]
            public string FileName;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct FileInformation
        {
            [FieldOffset(0)]
            public FILE_RENAME_INFO FILE_RENAME_INFO;

            // This causes collision ~ `because it contains an object field at offset 0 that is incorrectly aligned or overlapped by a non-object field`
            //[FieldOffset(0)]
            //public FILE_BASIC_INFO FILE_BASIC_INFO;
            //[FieldOffset(0)]
            //public FILE_DISPOSITION_INFO FILE_DISPOSITION_INFO;
        }


        [StructLayout(LayoutKind.Explicit)]
        internal struct FileInformation2
        {
            //[FieldOffset(0)]
            //public FILE_RENAME_INFO FILE_RENAME_INFO;

            // This causes collision ~ `because it contains an object field at offset 0 that is incorrectly aligned or overlapped by a non-object field`
            [FieldOffset(0)]
            public FILE_BASIC_INFO FILE_BASIC_INFO;
            //[FieldOffset(0)]
            //public FILE_DISPOSITION_INFO FILE_DISPOSITION_INFO;
        }

        public const uint FILE_ATTRIBUTE_NORMAL = 128;

        [DllImport("Kernel32.dll", SetLastError = true)]
        public static extern bool SetFileInformationByHandle(SafeHandle hFile, FileInformationClass FileInformationClass, ref FileInformation FileInformation, Int32 dwBufferSize);

        [DllImport("Kernel32.dll", SetLastError = true, EntryPoint = "SetFileInformationByHandle")]
        internal static extern bool SetFileInformationByHandle_BasicInfo(SafeHandle hFile, FileInformationClass FileInformationClass, ref FileInformation2 FileInformation, Int32 dwBufferSize);
    }
}