using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

public class WinAPI
{
    [DllImport("ntdll.dll", SetLastError = true)]
    public static extern IntPtr NtQueryInformationFile(IntPtr fileHandle, ref IO_STATUS_BLOCK IoStatusBlock, IntPtr pInfoBlock, uint length, FILE_INFORMATION_CLASS fileInformation);

    public struct IO_STATUS_BLOCK
    {
        uint status;
        ulong information;
    }
    public struct _FILE_INTERNAL_INFORMATION
    {
        public ulong IndexNumber;
    }
    public struct _FILE_ID_INFORMATION
    {
        public ulong VolumeSerialNumber;
        public ulong FileIdLow;
        public ulong FileIdHigh;
    }
    // Abbreviated, there are more values than shown
    public enum FILE_INFORMATION_CLASS
    {
        FileDirectoryInformation = 1,     // 1
        FileFullDirectoryInformation,     // 2
        FileBothDirectoryInformation,     // 3
        FileBasicInformation,         // 4
        FileStandardInformation,      // 5
        FileInternalInformation,      // 6
        FileIdInformation = 59,
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetFileInformationByHandle(IntPtr hFile, out BY_HANDLE_FILE_INFORMATION lpFileInformation);

    public struct BY_HANDLE_FILE_INFORMATION
    {
        public uint FileAttributes;
        public FILETIME CreationTime;
        public FILETIME LastAccessTime;
        public FILETIME LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }
}

public class Test
{
    public static int Main()
    {
        var test = new Test();

        test.ApproachA();

        return 0;
    }

    public ulong ApproachA()
    {
        WinAPI.IO_STATUS_BLOCK iostatus = new WinAPI.IO_STATUS_BLOCK();

        WinAPI._FILE_ID_INFORMATION objectIDInfo = new WinAPI._FILE_ID_INFORMATION();

        int structSize = Marshal.SizeOf(objectIDInfo);
        IntPtr memPtr = Marshal.AllocHGlobal(structSize);

        FileInfo fi = new FileInfo(@"c:\test\CsTest\CsTest.csproj");
        FileStream fs = fi.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        IntPtr res = WinAPI.NtQueryInformationFile(fs.Handle, ref iostatus, memPtr, (uint)structSize, WinAPI.FILE_INFORMATION_CLASS.FileIdInformation);

        objectIDInfo = (WinAPI._FILE_ID_INFORMATION)Marshal.PtrToStructure(memPtr, typeof(WinAPI._FILE_ID_INFORMATION));

        fs.Close();

        Marshal.FreeHGlobal(memPtr);

        return objectIDInfo.VolumeSerialNumber;

    }

    public ulong ApproachB()
    {
        WinAPI.BY_HANDLE_FILE_INFORMATION objectFileInfo = new WinAPI.BY_HANDLE_FILE_INFORMATION();

        FileInfo fi = new FileInfo(@"C:\Temp\testfile.txt");
        FileStream fs = fi.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        WinAPI.GetFileInformationByHandle(fs.Handle, out objectFileInfo);

        fs.Close();

        ulong fileIndex = ((ulong)objectFileInfo.FileIndexHigh << 32) + (ulong)objectFileInfo.FileIndexLow;

        return fileIndex;
    }
}
