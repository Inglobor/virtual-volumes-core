using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading.Tasks;

using static System.Runtime.InteropServices.JavaScript.JSType;

namespace WW.VV.Adapters.TFS.Native
{
#warning TODO: All imported from 'C:\code\R-main\Tech\Windows\System\Test\Client\Common\Core\Kernel\Native\NativeMethods.cs'. It won't work as-is due to PInvoke adjustments etc.

    [SuppressUnmanagedCodeSecurity]
    class NativeMethods
    {

        public delegate uint HandleIrpMjCreateDelegate([In, Out] ref InteropContext context, IntPtr path, uint creationDisposition, uint accessMode, uint shareMode, uint flagsAndAttributes, [Out] out uint createResult);
        public delegate uint HandleIrpMjCleanupDelegate([In] ref InteropContext context);
        public delegate uint HandleIrpMjCloseDelegate([In] ref InteropContext context);
        public delegate uint HandleIrpMjQueryInformation([In] ref InteropContext context,
            uint fileInformationClass, uint requestLength, [Out] out uint minimumResponseLength, [Out] out uint responseLength, IntPtr responseData);
        public delegate uint HandleIrpMjDirectoryControl([In] ref InteropContext context, byte function, uint flags,
            uint fileInformationClass, IntPtr path, uint requestLength, [Out] out uint minimumResponseLength, [Out] out uint responseLength, IntPtr responseData);
        public delegate uint HandleIrpMjRead([In] ref InteropContext context, long offset, uint requestLength, [Out] out uint bytesRead, IntPtr buffer);

        public struct VolumeCallbacks
        {
            public HandleIrpMjCreateDelegate Create;
            public HandleIrpMjCleanupDelegate Cleanup;
            public HandleIrpMjCloseDelegate Close;

            public HandleIrpMjQueryInformation QueryInformation;
            public HandleIrpMjDirectoryControl DirectoryControl;
            public HandleIrpMjRead Read;

            // TODO
        };

        public enum TargetFileSystem : uint
        {
            FatXX = 0,
            TFS = 1
        }

        public struct VolumeParameters
        {
            public uint MaxConcurrentRequests;
            public uint IrpTimeoutInMs;
            public uint IoBufferSizeInBytes;

            public TargetFileSystem TargetFS;
            // TODO
        }

        public struct VolumeSettings
        {
            public VolumeParameters Parameters;
            public VolumeCallbacks Callbacks;

            public Guid VolumeStableGUID;

            [MarshalAs(UnmanagedType.LPWStr, SizeConst = 512)]
            public string MountPath;
        };

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void TraceMessageDelegate(MessageSeverity severity, [MarshalAs(UnmanagedType.LPWStr)] string message);

        [DllImport("Radium.FS.Interop.x64.dll", CallingConvention = CallingConvention.Cdecl, SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool Initialize(TraceMessageDelegate traceCallback, uint minimumNumberOfWorkers);

        [DllImport("Radium.FS.Interop.x64.dll", CallingConvention = CallingConvention.Cdecl, SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool Finalize();

        [DllImport("Radium.FS.Interop.x64.dll", CallingConvention = CallingConvention.Cdecl, SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern uint CreateVolume([In] VolumeSettings settings, [Out] out uint handle);

        [DllImport("Radium.FS.Interop.x64.dll", CallingConvention = CallingConvention.Cdecl, SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern uint DestroyVolume([In] uint handle);
    }

    public enum MessageSeverity
    {
        Information = 0,
        Warning = 1,
        Error = 2
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 36)]
    struct FILE_BASIC_INFORMATION
    {
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public long ChangeTime;
        public UInt32 FileAttributes;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct FILE_NETWORK_OPEN_INFORMATION
    {
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public long ChangeTime;
        public ulong AllocationSize;
        public ulong EndOfFile;
        public UInt32 FileAttributes;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 22)]
    struct FILE_STANDARD_INFORMATION
    {
        public ulong AllocationSize;
        public ulong EndOfFile;
        public UInt32 NumberOfLinks;
        public byte DeletePending;
        public byte Directory;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 4)]
    struct FILE_EA_INFORMATION
    {
        public uint EaSize;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 4)]
    struct FILE_ACCESS_INFORMATION
    {
        public uint AccessFlags;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 4)]
    struct FILE_MODE_INFORMATION
    {
        public uint Mode;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 4)]
    struct FILE_ALIGNMENT_INFORMATION
    {
        public uint AlignmentRequirement;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 4)]
    struct FILE_CASE_SENSITIVE_INFORMATION
    {
        public uint Flags;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 8)]
    struct FILE_INTERNAL_INFORMATION
    {
        public ulong IndexNumber;
    }


    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 8)]
    struct FILE_POSITION_INFORMATION
    {
        public long CurrentByteOffset;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1, Size = 4)]
    /*unsafe */struct FILE_NAME_INFORMATION_CORE
    {
        [FieldOffset(0)]
        public uint FileNameLength;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    /*unsafe */struct FILE_NAME_INFORMATION
    {
        [FieldOffset(0)]
        public FILE_NAME_INFORMATION_CORE Core;
        [FieldOffset(4)]
        //public fixed char FileName[1];
        public char[] FileName;
    }

    [StructLayout(LayoutKind.Sequential /*, Pack = 1, Size = 22*/)]
    struct FILE_STANDARD_LINK_INFORMATION
    {
        public UInt32 NumberOfAccessibleLinks;
        public UInt32 TotalNumberOfLinks;
        //public BOOLEAN DeletePending;
        public bool DeletePending;
        //public BOOLEAN Directory;
        public bool Directory;
    };

    [StructLayout(LayoutKind.Explicit, Pack = 1/*, Size = ??*/)]
    struct FILE_ALL_INFORMATION
    {
        [FieldOffset(0)]
        public FILE_BASIC_INFORMATION BasicInformation;
        [FieldOffset(40)]
        public FILE_STANDARD_INFORMATION StandardInformation;
        [FieldOffset(64)]
        public FILE_INTERNAL_INFORMATION InternalInformation;
        [FieldOffset(72)]
        public FILE_EA_INFORMATION EaInformation;
        [FieldOffset(76)]
        public FILE_ACCESS_INFORMATION AccessInformation;
        [FieldOffset(80)]
        public FILE_POSITION_INFORMATION PositionInformation;

        [FieldOffset(88)]
        public FILE_MODE_INFORMATION ModeInformation;
        [FieldOffset(92)]
        public FILE_ALIGNMENT_INFORMATION AlignmentInformation;
        [FieldOffset(96)]
        public FILE_NAME_INFORMATION NameInformation;

        public const uint NameInformationOffset = 96;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1/*, Size = ??*/)]
    struct FILE_STAT_INFORMATION
    {
        [FieldOffset(0)]
        public ulong FileId;
        [FieldOffset(8)]
        public long CreationTime;
        [FieldOffset(16)]
        public long LastAccessTime;
        [FieldOffset(24)]
        public long LastWriteTime;
        [FieldOffset(32)]
        public long ChangeTime;
        [FieldOffset(40)]
        public ulong AllocationSize;
        [FieldOffset(48)]
        public ulong EndOfFile;
        [FieldOffset(56)]
        public uint FileAttributes;
        [FieldOffset(60)]
        public uint ReparseTag;
        [FieldOffset(64)]
        public uint NumberOfLinks;
        [FieldOffset(68)]
        public uint EffectiveAccess;
    }
    [StructLayout(LayoutKind.Explicit, Pack = 1/*, Size = ??*/)]
    struct FILE_STAT_LX_INFORMATION
    {
        [FieldOffset(0)]
        public FILE_STAT_INFORMATION StatInformation;

        [FieldOffset(72)]
        public uint LxFlags;
        [FieldOffset(76)]
        public uint LxUid;
        [FieldOffset(80)]
        public uint LxGid;
        [FieldOffset(84)]
        public uint LxMode;
        [FieldOffset(88)]
        public uint LxDeviceIdMajor;
        [FieldOffset(92)]
        public uint LxDeviceIdMinor;
    }

    //struct FILE_ID_INFORMATION
    //    {
    //    ULONGLONG VolumeSerialNumber;
    //    FILE_ID_128 FileId;
    //}

    [StructLayout(LayoutKind.Explicit, Pack = 1, Size = 96)]
    /*unsafe */
    struct FILE_BOTH_DIR_INFORMATION
    {
        [FieldOffset(0)]
        public uint NextEntryOffset;
        [FieldOffset(4)]
        public uint FileIndex;
        [FieldOffset(8)]
        public long CreationTime;
        [FieldOffset(16)]
        public long LastAccessTime;
        [FieldOffset(24)]
        public long LastWriteTime;
        [FieldOffset(32)]
        public long ChangeTime;
        [FieldOffset(40)]
        public ulong EndOfFile;
        [FieldOffset(48)]
        public ulong AllocationSize;
        [FieldOffset(56)]
        public uint FileAttributes;
        [FieldOffset(60)]
        public uint FileNameLength;
        [FieldOffset(64)]
        public uint EaSize;
        [FieldOffset(68)]
        public byte ShortNameLength;
        [FieldOffset(70)]
        //[MarshalAs(UnmanagedType.ByValArray, SizeConst = 12)]
        // public fixed char ShortName[12];
        public char[] ShortName;
        //[MarshalAs(UnmanagedType.ByValArray, SizeConst = 1)]
        [FieldOffset(94)]
        //public fixed char FileName[1];
        public char[] FileName;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1, Size = 104)]
    /*unsafe */
    struct FILE_ID_BOTH_DIR_INFORMATION
    {
        [FieldOffset(0)]
        public uint NextEntryOffset;
        [FieldOffset(4)]
        public uint FileIndex;
        [FieldOffset(8)]
        public long CreationTime;
        [FieldOffset(16)]
        public long LastAccessTime;
        [FieldOffset(24)]
        public long LastWriteTime;
        [FieldOffset(32)]
        public long ChangeTime;
        [FieldOffset(40)]
        public ulong EndOfFile;
        [FieldOffset(48)]
        public ulong AllocationSize;
        [FieldOffset(56)]
        public uint FileAttributes;
        [FieldOffset(60)]
        public uint FileNameLength;
        [FieldOffset(64)]
        public uint EaSize;
        [FieldOffset(68)]
        public byte ShortNameLength;
        [FieldOffset(70)]
        //[MarshalAs(UnmanagedType.ByValArray, SizeConst = 12)]
        // public fixed char ShortName[12];
        public char[] ShortName;
        [FieldOffset(96)]
        public long FileId;
        //[MarshalAs(UnmanagedType.ByValArray, SizeConst = 1)]
        [FieldOffset(104)]
        // public fixed char FileName[1];
        public char[] FileName;
    }

    static class Constants2
    {
        public const uint FILE_BOTH_DIR_INFORMATION_FileName = 94;
        public const uint FILE_ID_BOTH_DIR_INFORMATION_FileName = 104;
    }

    /// <summary>
    /// https://stackoverflow.com/questions/49409426/call-rtlisnameinexpression-from-net-code, to an extent.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct UNICODE_STRING
    {
        public UInt16 Length;
        public UInt16 MaxLength;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string Buffer;

        public UNICODE_STRING(string value)
        {
            Length = MaxLength = ((value == null) ? (UInt16)0 : (UInt16)(value.Length * sizeof(char)));
            Buffer = value;
        }
    }

    /// <summary>
    /// https://stackoverflow.com/questions/49409426/call-rtlisnameinexpression-from-net-code, to an extent.
    /// </summary>
    [SuppressUnmanagedCodeSecurity]
    static class WindowsApiNativeMethods
    {
        [DllImport("NtDll.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        public extern static bool RtlIsNameInExpression([In] ref UNICODE_STRING expression, [In] ref UNICODE_STRING name, [MarshalAs(UnmanagedType.U1)] bool ignoreCase, IntPtr upcaseTable);

        [DllImport("Kernel32.dll", EntryPoint = "RtlZeroMemory", SetLastError = false)]
        public static extern void RtlZeroMemory(IntPtr dest, IntPtr size);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(IntPtr hFile, [Out] IntPtr lpBuffer, uint nNumberOfBytesToRead, out uint lpNumberOfBytesRead, [In] IntPtr lpOverlapped);
    }

}
