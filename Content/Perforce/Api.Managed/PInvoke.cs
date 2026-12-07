using System.Numerics;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;

namespace WW.VV.Content.Perforce.Api.Managed
{
    public enum PrintLineEndingFormat : uint
    {
        Implicit = 0,
        Unix = 1,
        Windows = 2,
        Mac = 3
    };

    public enum TimeOutHandlingMode : uint
    {
        None = 0,
        Report = 1,
        Abort = 2,
    };

    public struct TimeOutConfiguration
    {
        public ulong m_InUseSoftTimeOut = ulong.MaxValue;
        public ulong m_InUseHardTimeOut = ulong.MaxValue;
        public ulong m_IdleSoftTimeOut = ulong.MaxValue;
        public ulong m_IdleHardTimeOut = ulong.MaxValue;

        public TimeOutConfiguration()
        {
        }
    };

    /// <summary>
    /// Wrapper for accessing the native API functionality.
    /// </summary>
    internal class PInvoke
    {
        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult Initialize(out IntPtr handle, HandleTraceCallback? handleTraceCallback = default , int debugLevel = -1);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult Finalize(IntPtr handle);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult Tick(IntPtr handle, ulong timestamp);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult ConfigureTimeoutBehavior(IntPtr handle, ref TimeOutConfiguration configuration);

        public enum ApiLogLevel: uint
        {
            Debug = 0,
            Verbose = 1,
            Info = 2,
            Warning = 3,
            Error = 4,
            Fatal = 5,
        }

        public enum ApiResult : uint
        {
            Success = 0,
            Error = 1,
        }

        public enum RequestScope : uint
        {
            File = 0,
            Directory = 1,
            SubTree = 2,
            Stream = 3,
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleTraceCallback(string message, ApiLogLevel severity);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleContentCallback(IntPtr buffer, int length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleContentCallback2(IntPtr buffer, int length, int isTextual, int writeFromBeginning);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate ApiResult HandleRevContentCallback(string content, out uint revisionNumber);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleStandardContentCallback(string content);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleWorkspaceFileRecordCallback(string depotPath, string? logicalPath, uint logicalPathOffset, uint action, uint fileType, uint revision, uint changeList, ulong clTime, ulong modTime, ulong fileSize);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int IsCancelledCallback();

        /// <summary>
        /// Yields file record for depot structural queries.
        /// </summary>
        /// <param name="depotSubPath">Logical path relative to depot path used for the query.</param>
        /// <param name="action"></param>
        /// <param name="fileType"></param>
        /// <param name="revision"></param>
        /// <param name="changeList"></param>
        /// <param name="clTime"></param>
        /// <param name="modTime"></param>
        /// <param name="fileSize"></param>
        /// <remarks>
        /// <paramref name="depotSubPath"/> is e.g. `/c` when full file depot path would be `//a/b/c` and query would be done with `//a/b`.
        /// </remarks>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleDepotFileRecordCallback(string depotSubPath, uint action, uint fileType, uint revision, uint changeList, ulong clTime, ulong modTime, ulong fileSize);
        /// <summary>
        /// Yields file record for stream structural queries (= possibly different path within depot and on client side).
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleStreamFileRecordCallback(string streamPath, string depotPath, uint action, uint fileType, uint revision, uint changeList, ulong clTime, ulong modTime, ulong fileSize);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleDepotDirRecordCallback(string streamSubPath, string depotPath);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleDepotFileSizeRecordCallback(string depotPath, uint revision, ulong fileSize);

        /// <summary>
        /// Yields file record for depot library queries.
        /// </summary>
        /// <param name="depotSubPath">Logical path relative to depot path used for the query.</param>
        /// <param name="libraryPath"></param>
        /// <param name="libraryRev"></param>
        /// <remarks>
        /// <paramref name="depotSubPath"/> is e.g. `/c` when full file depot path would be `//a/b/c` and query would be done with `//a/b`.
        /// </remarks>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleLibraryFileRecordCallback(string depotSubPath, string libraryPath, string libraryRev);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void HandleWorkspaceLibraryFileRecordCallback(string depotSubPath, uint revision, string libraryPath, string libraryRev);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult PrintFile(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, string depotPath, int changelist, HandleContentCallback2 handleContentCallback, PrintLineEndingFormat lineEndFormat);
        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult PrintFileToPath(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, string depotPath, int changelist, string localPath);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult PrintFileByRevision(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, string depotPath, ulong fileRevision, bool isShelve, HandleContentCallback2 handleContentCallback, bool streamFullFile, ulong offset, ulong length, PrintLineEndingFormat lineEndFormat, bool verbose);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetNodeContent(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, string depotPath, string fieldSetString, int targetChangelist, int safeChangelist, out int actualChangelist, HandleRevContentCallback handleContentCallback, HandleStandardContentCallback handleNodeContentCallback);
        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetStreamNodeDirs(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, string depotPath, int targetChangelist, HandleDepotDirRecordCallback handleRecordCallback, IsCancelledCallback isCancelled);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetStreamNodeFiles(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, string depotPath, int targetChangelist, HandleStreamFileRecordCallback handleRecordCallback, IsCancelledCallback isCancelled);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetStreamNodeLastChangelist(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, string depotPath, int targetChangelist, out int actualChangelist);


        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetWorkspaceNodeFiles(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, string streamName, string workspaceName, string workspacePath, string fieldSetString, HandleStandardContentCallback handleNodeContentCallback);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetWorkspaceNodeDirs(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, string streamName, string workspaceName, string workspacePath, HandleStandardContentCallback handleNodeContentCallback);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetStreamTreeContent(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string depotPath, int targetChangelist, [MarshalAs(UnmanagedType.LPStr)] string fieldSetString, HandleStreamFileRecordCallback handleNodeContentCallback, IsCancelledCallback isCancelled);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetTreeContent(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string depotPath, bool isStream, int targetChangelist, [MarshalAs(UnmanagedType.LPStr)] string fieldSetString, HandleDepotFileRecordCallback handleNodeContentCallback, IsCancelledCallback isCancelled);
        
        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetShelveContent(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, int targetChangelist, [MarshalAs(UnmanagedType.LPStr)] string fieldSetString, HandleStandardContentCallback handleNodeContentCallback);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetWorkspaceContent(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string workspaceName, string? prefix, [MarshalAs(UnmanagedType.LPStr)] string fieldSetString, HandleWorkspaceFileRecordCallback handleNodeContentCallback, IsCancelledCallback isCancelled);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetStream(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string streamPath, int revision, HandleStandardContentCallback onBufferReadyInst);


        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetShelve(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, int revision, HandleStandardContentCallback contentCallback);

        // TODO: Additional args to customize the workspace (platform/CRLF etc.)
        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult CreateStreamWorkspace(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string depotPath, [MarshalAs(UnmanagedType.LPStr)] string workspaceName);
        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult CreateWorkspace(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string depotPath, [MarshalAs(UnmanagedType.LPStr)] string workspaceName);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult DestroyWorkspace(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string workspaceName);
        
        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetWorkspaceSizes(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string workspaceName, int revision, HandleDepotFileSizeRecordCallback contentCallback, IsCancelledCallback isCancelled);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetPathKeys(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, RequestScope scope, [MarshalAs(UnmanagedType.LPStr)] string depotPath, int targetChangelist, HandleLibraryFileRecordCallback handleLibraryFileRecord);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult GetWorkspaceKeys(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string workspaceName, HandleWorkspaceLibraryFileRecordCallback handleLibraryFileRecord);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult PrintWorkspace(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string workspaceName, [MarshalAs(UnmanagedType.LPStr)] string format, bool tagged, HandleStandardContentCallback callback);

        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern ApiResult SyncWorkspaceOnServer(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string server, [MarshalAs(UnmanagedType.LPStr)] string user, [MarshalAs(UnmanagedType.LPStr)] string? tickets, [MarshalAs(UnmanagedType.LPStr)] string? trustFile, [MarshalAs(UnmanagedType.LPStr)] string workspaceName, uint revision, HandleStandardContentCallback callback);
    }
}