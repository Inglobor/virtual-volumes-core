using Microsoft.Win32.SafeHandles;
using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Runtime.InteropServices;
using WW.VV.Common.OpSync.Generic2;
using WW.VV.Content.Perforce.ContentServer.Standard.Streaming;
using System;
using System.Reflection.Metadata;
using WW.VV.Content.Perforce.ContentServer.PInvoke.Windows;
using WW.Common.IO;
using WW.VV.Content.Perforce.Api.Managed;
using Perforce.P4;
using WW.VV.Content.Perforce.ContentServer.Shelve;
using System.IO;
using WW.VV.Content.Perforce.ContentServer.PInvoke.Linux;
using System.Security.Permissions;

namespace WW.VV.Content.Perforce.ContentServer.Standard
{
    /// <summary>
    /// Represents access context for a file, including streaming in.
    /// </summary>
    /// <remarks>
    /// There should be an invariant for references - do not close handle if there are refs being held (except for the "caller/closer").
    /// 
    /// Note that refs here do NOT denote lifetime but rather clients (or TODO: I could use them for lifetime where framework holds a ref too, if it makes sense).
    /// </remarks>
    class FullFileAccessContext : FileAccessContextBase, IRefcountable, IDisposable, IFileContentProvider<StandardContentServerRequestContext>
    {
        internal string m_LocalPath;
        internal Server m_Owner;

        private DepotObjectHandle m_TypedHandle;
        private readonly ILogger m_Logger;

        public DepotObjectHandle TypedHandle => m_TypedHandle;

        public FullFileAccessContext(Server server, string localPath, DepotObjectHandle typedHandle, ILogger logger)
        {
            m_Logger = logger;

            // TODO: Require canonicalized already!
            m_LocalPath = PathExt.CanonicalizePhysicalPath(localPath);
            m_Owner = server;

            m_TypedHandle = typedHandle;
        }

        public int GetVersion()
        {
            return Interlocked.CompareExchange(ref m_Version, 0, 0);
        }

        private volatile int m_Version;

        public void OnWrite()
        {
            Interlocked.Increment(ref m_Version);
        }

        /// <summary>
        /// Ensures there's a content available for IO/read at given file segment.
        /// </summary>
        /// <param name="offset">Offset of the segment to ensure.</param>
        /// <param name="length">Length of the segment to ensure.</param>
        /// <remarks>
        /// TODO: ensure this only gets called with ref held (using specific accessor able to invoke private API members?).
        /// </remarks>
        public override bool EnsureContent(StandardContentServerRequestContext requestContext, ulong offset, ulong length)
        {
            bool fileAvailable = false, streamingPending = false;
            ulong bytesAvailable = 0;

            lock (HandleLock)
            {
                if (m_IoError)
                {
                    return false;
                }

                fileAvailable = m_FileAvailableLocally;
                streamingPending = m_DownloadNecessary;
                bytesAvailable = m_FileBytesReceived;
            }

            if (fileAvailable)
            {
                // Nothing to do, the file is here.
                return true;
            }

            ulong desiredOffset = offset + length;

            if (streamingPending && (bytesAvailable >= desiredOffset))
            {
                // Nothing to do, enough of the file is here.
                return true;
            }

            return StreamContent(requestContext, offset, length);
        }

        private bool StreamContent(StandardContentServerRequestContext requestContext, ulong offset, ulong length)
        {
            WaitHandle? streamingWaitHandle = null;
            ulong desiredOffset = offset + length;

            // Begin streaming the file
            Task<bool>? taskToStart = null;
            IStreamingRequestContext? streamingContext = null;

            // TODO: streamingWaitHandle should actually be a context so I can release it once it is not needed anymore (and I understand _when_ is this 'I don't need it anymore' ~ via refs)

            ControlContext<object> controlContext = new();
            bool initiatingStreamingContext = false, waitingForStreamingContext = false;

            try
            {
                lock (HandleLock)
                {
                    if (m_DownloadNecessary == false)
                    {
                        // Download completed in the meantime?
                        return true;
                    }

                    if (m_StreamingContext != null)
                    {
                        streamingContext = m_StreamingContext;

                        // TODO: Addref this!
                    }
                    else
                    {
                        if (m_StreamingContextBeingConstructed == false)
                        {
                            initiatingStreamingContext = true;
                            m_StreamingContextConstructionControlContext = controlContext;
                            m_StreamingContextBeingConstructed = true;
                        }
                        else
                        {
                            System.Diagnostics.Debug.Assert(m_StreamingContextConstructionControlContext != null);

                            waitingForStreamingContext = true;
                            m_StreamingContextConstructionControlContext.RegisterForWait(controlContext);
                        }
                    }
                }
            }
            catch
            {
                // TODO Lock? Scope of the try-catch?
                m_IoError = true;

                return false;
            }

            if (streamingContext == null)
            {
                if (initiatingStreamingContext)
                {
                    FullFileSynchronousStreamingRequest streamingRequestCtx = new FullFileSynchronousStreamingRequest() { Owner = this, FileAccessContext = new LocalStreamingContext() { Owner = this, TypedHandle = TypedHandle }, Extent = new StreamingRequestExtent() { Offset = 0, Length = ulong.MaxValue } };

                    lock (HandleLock)
                    {
                        m_StreamingContext = streamingRequestCtx;
                    }

                    streamingContext = streamingRequestCtx;
                    
                    bool res = streamingRequestCtx.PerformIO();

                    if (res == false)
                    {
                        // TODO: I should be collecting more accurate information on the actual error ~ P4 error code/status etc.

                        m_Logger.LogError("[TODO] Streaming IO failed: {Path}", TypedHandle.DepotPath);
                    }

                    streamingRequestCtx.OnStreamingComplete(res);

                    controlContext.Complete(streamingRequestCtx);
                }
                else
                {
                    System.Diagnostics.Debug.Assert(waitingForStreamingContext);

                    controlContext.Wait();
                    streamingContext = controlContext.FetchResult() as IStreamingRequestContext;
                }
            }

            // TODO: Implement waiting for just an offset again...
            streamingContext.WaitForCompletion();

            return true;
        }

        /// <summary>
        /// Ensures there's a content available for IO/read at given file segment.
        /// </summary>
        /// <param name="offset">Offset of the segment to ensure.</param>
        /// <param name="length">Length of the segment to ensure.</param>
        /// <remarks>
        /// TODO: ensure this only gets called with ref held (using specific accessor able to invoke private API members?).
        /// </remarks>
        public override ReadResult Read(StandardContentServerRequestContext requestContext, byte[] buffer, ulong offset, ulong length, uint? minimalExpectedLength)
        {
            // Ensure the handle is opened. I hold a ref to self so once ensured the handle is guaranteed to stay open.
            SafeFileHandle? handle = GetFileHandleWithRef(requestContext);

            if (handle == null)
            {
                // Failed to acquire the handle.
                return new ReadResult() { Result = false };
            }

            uint bytesRead = (uint) ReadIntern(buffer, offset, length, handle);

            OnContentBytesRead(bytesRead);

            return new ReadResult() { Result = true, BytesRead = bytesRead };
        }

        //public async Task<ReadResult> ReadAsync(Context0 requestContext, byte[] buffer, ulong offset, ulong length)
        //{
        //    //// Ensure the handle is opened. I hold a ref to self so once ensured the handle is guaranteed to stay open.
        //    SafeFileHandle? handle = GetFileHandleWithRef(requestContext);

        //    if (handle == null)
        //    {
        //        // Failed to acquire the handle.
        //        return new ReadResult() { Result = false };
        //    }

        //    return new ReadResult() { Result = true, BytesRead = (uint)ReadIntern(buffer, offset, length, handle) };
        //}

        private static int ReadIntern(byte[] buffer, ulong offset, ulong length, SafeFileHandle? handle)
        {
            Span<byte> bytes = new Span<byte>(buffer, 0, (int)length);

            return RandomAccess.Read(handle, bytes, (long)offset);
        }

        // TODO: Use/maintain this in conjunction with native print API?
        // Of maybe more like "init this on first access/on boot"?
        private bool m_FileAvailableLocally = false;
        private bool m_DownloadNecessary = true;
        private bool m_IoError = false;

        // Note: this is specific to the "I'm streaming in everything" implementation.
        private ulong m_FileBytesReceived;
        private ulong m_FileLength123;

        protected override ulong GetInstantFileSizeEstimate()
        {
            // It should not be a problem to yield this as estimate ~ maintenance would not hit until the file is fully streamed in due to refs.
            return m_FileLength123;
        }

        public override bool EnsureFileHandleWithRef(StandardContentServerRequestContext requestContext)
        {
            return (GetFileHandleWithRef(requestContext) != null);
        }

        /// <summary>
        /// Creates file handle.
        /// </summary>
        /// <returns>File handle as created, or null if IO failed.</returns>
        /// <remarks>Only call this when you own a reference.</remarks>
        private SafeFileHandle? GetFileHandleWithRef(StandardContentServerRequestContext requestContext)
        {
            ControlContext<SafeFileHandle>? context = null;
            bool waiting = false;

            try
            {
                lock (HandleLock)
                {
                    if (m_FileHandle != null)
                    {
                        return m_FileHandle;
                    }

                    context = requestContext.AcquireControlContext();

                    if (m_CreateHandleOp != null)
                    {
                        // Someone else creating the handle already
                        waiting = true;
                        m_CreateHandleOp.RegisterForWait(context);
                    }
                    else
                    {
                        // I'm creating the handle/file
                        m_CreateHandleOp = context;
                    }
                }

                if (waiting == false)
                {
                    (SafeFileHandle? temporaryHandle, bool createdNew) = CreateHandleInternal();

                    long length = 0;

                    if (temporaryHandle != null && createdNew == false)
                    {
                        // TODO: Error handling
                        (bool res, length) = Platform_GetSizeFromHandle(temporaryHandle);
                    }

                    m_Logger.LogTrace("Queried size of local file '{Path}': {Length}. {Handle}; {New}", m_LocalPath, length, temporaryHandle, createdNew);

                    lock (HandleLock)
                    {
                        m_FileHandle = temporaryHandle;

                        if (m_FileHandle != null || createdNew)
                        {
                            m_DownloadNecessary = createdNew;
                            m_FileAvailableLocally = (createdNew == false);
                            m_IoError = false;
                            m_FileBytesReceived = (createdNew ? 0 : ulong.MaxValue);

                            m_FileLength123 = (ulong) length;
                        }
                        else
                        {
                            m_DownloadNecessary = false;
                            m_FileAvailableLocally = false;
                            m_IoError = true;
                            m_FileBytesReceived = 0;
                        }

                        m_CreateHandleOp = null;
                    }

                    context.Complete(temporaryHandle);

                    return temporaryHandle;
                }
                else
                {
                    context.Wait();

                    return context.FetchResult();
                }
            }
            finally
            {
                if (context != null)
                {
                    requestContext.ReleaseControlContext(context);
                }
            }
        }

        public (bool, long) Platform_GetSizeFromHandle(SafeFileHandle? handle)
        {
            long size;

            // TODO: Error handling!!!
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                bool res = WW.VV.Content.Perforce.ContentServer.PInvoke.Windows.NativeMethods.GetFileSizeEx(handle.DangerousGetHandle(), out size);

                return (res, size);
            }
            else
            {
                m_Logger.LogTrace("Getting file size on {Platform} ({Platform2})", Environment.OSVersion.Platform, OperatingSystem.IsLinux() ? "Linux" : OperatingSystem.IsMacOS() ? "Mac" : OperatingSystem.IsMacCatalyst() ? "Mac Catalyst" : "???");

                int result = 0;
                long sizeX;

                if (OperatingSystem.IsLinux())
                {
                    NativeMethodsLx.T_NativeApi_Stat stat = new();

                    result = NativeMethodsLx.fstat(handle.DangerousGetHandle(), ref stat);
                    sizeX = stat.st_size;
                }
                else
                {
                    NativeMethodsMac.T_NativeApi_Stat64 stat = new();

                    result = NativeMethodsMac.fstat64(handle.DangerousGetHandle(), ref stat);
                    sizeX = stat.st_size;

                    // m_Logger.LogDebug("\tMac stat: {X1} {X2} {X3} {X4} {X5} {X6} {X7} {X8} {X9} {X10} {X11} {X12} {X13} {X14} {X15} {X16}", stat.st_dev, stat.st_mode.ToString("x"), stat.st_nlink, stat.st_ino, stat.st_uid, stat.st_gid, stat.st_rdev, stat.st_atime_, stat.st_mtime_, stat.st_ctime_, stat.st_birthtime_, stat.st_size, stat.st_blocks, stat.st_blksize, stat.st_flags.ToString("x"), stat.st_gen);
                }

                // m_Logger.LogInformation("\t{Size}: {Res}", sizeX, result);

                return ((result == 0), sizeX);
            }
        }

        /// <summary>
        /// Obtains current file handle.
        /// </summary>
        private SafeFileHandle? TryGetFileHandleWithRef()
        {
            lock (HandleLock)
            {
                return m_FileHandle;
            }
        }

        private (SafeFileHandle?, bool) CreateHandleInternal()
        {
            m_Logger.LogTrace("CreateHandle: {path}", this.m_LocalPath);

            // Try open existing file
            {
                (int fullFileOpenError, SafeFileHandle existingHandleWrapper) = FragmentableFileAccessContext.Platform_OpenFile(m_LocalPath);

                if (existingHandleWrapper.IsInvalid == false)
                {
                    // Final file exists
                    // If there are other files (idx etc.) these are to be cleaned up asynchronously
                    return (existingHandleWrapper, false);
                }

#warning WTF: Why am I creating the dir here and why do I claim to "be creating new file" below when I'm not at all? Check with callers ~ did the logic shift there?
                // TODO Constant!
                if (fullFileOpenError == 3)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FragmentableFileAccessContext.Platform_CanonicalizePath(m_LocalPath)));
                }
                else if (fullFileOpenError != 2)  // Not found
                {
                    throw new InvalidOperationException("TODO");
                }
            }

            // Note: I should be creating sparse file if this were to stream in just segments

            // Try opening existing file - I think this will just throw, I need native API here :]
            // I'm ok with two open/create calls in case of new files since I want to apply the "delete on close" for new files only.
            //var temporaryHandle = File.OpenHandle(m_LocalPath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);

            {
                m_Logger.LogTrace("CreateHandle: {path}: file does not exist, created new", this.m_LocalPath);

                //(int error, SafeFileHandle handleWrapper) = FragmentableFileAccessContext.Platform_CreateFile(m_LocalPath + ".tmp", sparse: false);

                //if (handleWrapper.IsInvalid)
                //{
                //    #warning TODO:!!
                //    // TODO
                //    Debugger.Break();
                //}

                return (null, true);
            }
        }

        public override ulong GetFileLength()
        {
            lock (HandleLock)
            {
                return m_FileLength123;
            }
        }

        private ControlContext<SafeFileHandle>? m_CreateHandleOp;

        // TODO: I can't use this just like that as caller would be forced to stream the file in whole before proceeding, which is undesirable. I need 'streamer' service to own these operations, and only have callers wait for the outcome.
        //private ControlContext<object>? m_StreamFileOp;

        private Task<bool>? m_StreamFileTask;
        private ManualResetEvent? m_StreamingProgressEvent;

        private IStreamingRequestContext? m_StreamingContext;
        private bool m_StreamingContextBeingConstructed;
        private ControlContext<object>? m_StreamingContextConstructionControlContext;

        private object HandleLock => this;

        private SafeFileHandle? m_FileHandle;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // TODO: dispose managed state (managed objects)
                m_FileHandle?.Dispose();
                m_FileHandle = null;
            }

            // TODO: free unmanaged resources (unmanaged objects) and override finalizer
            // TODO: set large fields to null

            base.Dispose(disposing);
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        ~FullFileAccessContext()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: false);
        }

        #region Service streaming!

        public void NotifyWrittenOffset(ulong offset)
        {
            ManualResetEvent? waitHandle;

            lock (HandleLock)
            {
                waitHandle = m_StreamingProgressEvent;
                m_FileBytesReceived = Math.Max(m_FileBytesReceived, offset);
            }

            waitHandle?.Set();
            waitHandle?.Reset();
        }

        public void NotifyIoComplete(bool ioResult)
        {
            bool effectiveIoResult = ioResult;
            SafeFileHandle? handle = default;

            if (ioResult == false)
            {
                m_Logger.LogError("Failed to stream file '{Path}' from server", this.TypedHandle.DepotPath);
                m_Owner.NotifyNetworkIoError(this);
            }
            else
            {
                (int fullFileOpenError, SafeFileHandle existingHandleWrapper) = FragmentableFileAccessContext.Platform_OpenFile(m_LocalPath + ".tmp");

                if (existingHandleWrapper.IsInvalid)
                {
                    effectiveIoResult = false;

                    m_Logger.LogError("Failed to re-open file '{Path}' streamed from server with API result {ErrorCode}", this.TypedHandle.DepotPath, fullFileOpenError);
                    m_Owner.NotifyNetworkIoError(this);
                }
                else
                {
                    handle = existingHandleWrapper;

                    lock (HandleLock)
                    {
                        m_FileHandle = existingHandleWrapper;
                    }
                }
            }

            bool aggregateResult = effectiveIoResult;
            ManualResetEvent? waitHandle = default;
            long length = default;

            if (aggregateResult)
            {
                (bool res, length) = Platform_GetSizeFromHandle(handle);

                if (res == false)
                {
                    this.m_Logger.LogError("Failed to query size of local file '{Path}': {ErrorCode}", this.m_LocalPath, Marshal.GetLastSystemError());
                    this.m_Owner.NotifyLocalIoError(this);
                }

                aggregateResult &= res;
            }

            m_Logger.LogTrace("Queried size of local file '{Path}' on IO complete: {Length}. {Res}", m_LocalPath, length, aggregateResult);

            lock (HandleLock)
            {
                waitHandle = m_StreamingProgressEvent;

                if (aggregateResult == true)
                {
                    // TODO: only if "ok"?
                    m_FileBytesReceived = ulong.MaxValue;
                    m_FileAvailableLocally = true;
                    m_DownloadNecessary = false;
                    m_StreamFileTask = null;

                    m_FileLength123 = (ulong)length;
                    m_IoError = false;
                }
                else
                {
                    m_FileBytesReceived = ulong.MaxValue;
                    m_FileAvailableLocally = false;
                    m_DownloadNecessary = true;
                    m_StreamFileTask = null;

                    m_FileLength123 = (ulong)length;
                    m_IoError = true;
                }
            }

            waitHandle?.Set();

            // TODO: Further error handling here
            if (aggregateResult)
            {
                Platform_RenameFileByHandle(handle, m_LocalPath, m_LocalPath + ".tmp");

                m_Logger.LogDebug("StreamContentToLocalFileViaService: {path}, file renamed", this.m_LocalPath);
            }

            // throw new NotImplementedException();
        }

        private static void Platform_CloseHandle(SafeFileHandle handle)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                NativeMethods.CloseHandle(handle.DangerousGetHandle());
            }
            else
            {
                NativeMethodsLx.close((int) handle.DangerousGetHandle());
            }
        }

        public static bool Platform_RenameFileByHandle(SafeFileHandle handle, string targetPath, string sourcePath)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                string fullPath = @"\\?\" + PathExt.CanonicalizePhysicalPath(targetPath);

#warning TODO: Need to allocate the path buffer dynamically!!!
                NativeMethods2.FileInformation info = new();

                info.FILE_RENAME_INFO.ReplaceIfExists = false;
                info.FILE_RENAME_INFO.RootDirectory = IntPtr.Zero;
                info.FILE_RENAME_INFO.FileNameLength = (uint)(fullPath.Length * 2);
                info.FILE_RENAME_INFO.FileName = fullPath;

                bool xres = NativeMethods2.SetFileInformationByHandle(handle, NativeMethods2.FileInformationClass.FileRenameInfo, ref info, Marshal.SizeOf(info));
                int lastError = Marshal.GetLastWin32Error();

                System.Diagnostics.Debug.Assert(xres);

                return true;
            }
            else
            {
                string fullPath = PathExt.CanonicalizePhysicalPath(targetPath).Replace('\\', '/');
                string fullSourcePath = PathExt.CanonicalizePhysicalPath(sourcePath).Replace('\\', '/');

                int res = NativeMethodsLx.link(fullSourcePath, fullPath);

                if (res != 0)
                {
                    int lastError = Marshal.GetLastSystemError();

                    // TODO: 
                    return false;
                }

                int res2 = NativeMethodsLx.unlink(fullSourcePath);

                if (res2 != 0)
                {
                    int lastError = Marshal.GetLastSystemError();

                    // TODO: 
                    return false;
                }

                // Close & reopen the handle? Is it needed, I should still point to >>the<< underlying file..?
                // NativeMethodsLx.close((int) handle.DangerousGetHandle());

                return true;
            }
        }

        public void HandleExtentWrite(StreamingRequestExtent extent, byte[] content, int bytesToWrite)
        {
            var handle = GetFileHandleWithRef(null!);
            var span = new ReadOnlySpan<byte>(content, 0, bytesToWrite);

            RandomAccess.Write(handle!, span, (long) extent.Offset);
            OnWrite();
        }

        public override MaintenanceAction CheckForMaintenance(bool terminalMaintenance)
        {
            if (terminalMaintenance || ((GetRefs() == 0) && IsExpired(DateTime.UtcNow)))
            {
                // TODO: Only flush if there are changes in this session - use `m_Version`?
                return (MaintenanceAction.Flush | MaintenanceAction.Remove);
            }

            return MaintenanceAction.None;
        }

        public override UsageToken GetToken()
        {
            return new UsageToken(GetRefs(), GetVersion());
        }

        public override void Flush(StandardContentServerRequestContext requestContext, bool terminal)
        {
            SafeFileHandle? handle = TryGetFileHandleWithRef();

            if (handle == null)
            {
                return;
            }

            FragmentableFileAccessContext.Platform_FlushFileBuffers(handle);
        }

        class LocalStreamingContext: IFileStreamingClient
        {
            public DepotObjectHandle TypedHandle { get; init; }

            public FullFileAccessContext Owner { get; init; }
            public bool Verbose => false;

            public void HandleExtentWrite(StreamingRequestExtent value, byte[] bytes, int bytesWritten)
            {
                throw new InvalidOperationException();
            }

            public void NotifyIoComplete(ulong totalBytesWritten, bool ioResult)
            {
                Owner.NotifyIoComplete(ioResult);

                // TODO: This should release the handle ref!?
            }

            public void NotifyWrittenOffset(ulong notifyWriteOffset)
            {
                throw new InvalidOperationException();
            }

            public bool PerformIo(IWriteCallback writeCallback, ulong? offset, ulong? length)
            {
                throw new InvalidOperationException();
            }
        }
        #endregion
    }

    /// <summary>
    /// Request to stream content for given file access context.
    /// </summary>
    class FullFileSynchronousStreamingRequest : IQueueable<StreamingRequest>, IStreamingRequestContext
    {
        public FullFileAccessContext Owner { get; init; }

        public IFileStreamingClient? FileAccessContext { get; set; }
        public StreamingRequestExtent? Extent { get; set; }

        public StreamingRequest? Next { get; set; }

        private volatile int m_StreamingComplete = 0;
        private volatile int m_StreamingFailed = 0;
        // private ulong m_TotalBytesWritten;
        private ulong m_WriteMark = 0;
        private readonly object m_Lock = new();

        private readonly ManualResetEventSlim m_CompletionEvent = new(false);

        internal void OnStreamingComplete(bool streamResult)
        {
            int streamingFailed = streamResult ? 0 : 1;

            lock (m_Lock)
            {
                m_StreamingComplete = 1;
                m_StreamingFailed = streamingFailed;
                // m_TotalBytesWritten = totalBytesWritten;
            }

            FileAccessContext!.NotifyIoComplete(0, streamingFailed == 0);
            m_CompletionEvent.Set();
            FileAccessContext = null;
        }

        public bool WaitForCompletion(TimeSpan? timeout = null)
        {
            m_CompletionEvent.Wait();

            return true;
        }

        internal bool PerformIO()
        {
            // Synchronously stream the file to temporary path
            return Owner.m_Owner.Api.PrintDepotFileToLocalPath(Owner.TypedHandle.ConnectionConfiguration, Owner.TypedHandle.DepotPath, Owner.TypedHandle.Revision, FragmentableFileAccessContext.Platform_CanonicalizePath(Owner.m_LocalPath + ".tmp"));
        }
    }
}
