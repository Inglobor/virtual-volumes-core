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

namespace WW.VV.Content.Perforce.ContentServer.Shelve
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
        private string m_LocalPath;
        private Server m_Owner;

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

        // TODO: Abstract refs to base
        private volatile int m_RefCount;

        public void ReleaseRef()
        {
            ExtendExpiration();
            Interlocked.Decrement(ref m_RefCount);
        }

        public void AddRef()
        {
            Interlocked.Increment(ref m_RefCount);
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

        public int GetRefs()
        {
            return Interlocked.CompareExchange(ref m_RefCount, 0, 0);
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
            //// Ensure the handle is opened. I hold a ref to self so once ensured the handle is guaranteed to stay open.
            //SafeFileHandle? handle = await GetFileHandleWithRef();

            //if (handle == null)
            //{
            //    // Failed to acquire the handle.
            //    return false;
            //}
            // TODO: The ^ is premature, I don't need handle as the first thing, I need to check whether file offset is available first.

            bool fileAvailable = false, streamingPending = false;
            ulong bytesAvailable = 0;
            // TODO: Use me
            WaitHandle? streamingWaitHandle = null;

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
                    var handle = GetFileHandleWithRef(requestContext);
                    IStreamingRequestContext streamingRequestCtx = m_Owner.StreamingService.StreamContent(new LocalStreamingContext() { Owner = this, TypedHandle = TypedHandle, Handle = handle }, new StreamingRequestExtent() { Offset = 0, Length = ulong.MaxValue });


                    lock (HandleLock)
                    {
                        m_StreamingContext = streamingRequestCtx;
                    }

                    streamingContext = streamingRequestCtx;
                    #warning TODO: This is wrong, the Complete call should be done after the wait?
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

            return new ReadResult() { Result = true, BytesRead = (uint)ReadIntern(buffer, offset, length, handle) };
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
                        bool res = WW.VV.Content.Perforce.ContentServer.PInvoke.Windows.NativeMethods.GetFileSizeEx(temporaryHandle.DangerousGetHandle(), out length);
                    }

                    lock (HandleLock)
                    {
                        m_FileHandle = temporaryHandle;

                        if (m_FileHandle != null)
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
            SafeFileHandle? temporaryHandle;
            bool createdNew;

            m_Logger.LogTrace("CreateHandle: {path}", this.m_LocalPath);

            // Try open existing file
            {
                // TODO Use string builder from context?
                // TODO Force path with prefix already?
                string decoratedPath = @"\\?\" + m_LocalPath;

                // TODO: Use size hint?
                IntPtr payload = PInvoke.Windows.NativeMethods.CreateFile(decoratedPath, PInvoke.Windows.NativeMethods.EFileAccess.GenericRead | PInvoke.Windows.NativeMethods.EFileAccess.GenericWrite, PInvoke.Windows.NativeMethods.EFileShare.Read | NativeMethods.EFileShare.Write | NativeMethods.EFileShare.Delete, IntPtr.Zero, PInvoke.Windows.NativeMethods.ECreationDisposition.OpenExisting, PInvoke.Windows.NativeMethods.EFileAttributes.Normal, IntPtr.Zero);

                temporaryHandle = new SafeFileHandle(payload, true);
                createdNew = false;

                int error = Marshal.GetLastWin32Error();

                if (temporaryHandle.IsInvalid == false)
                {
                    return (temporaryHandle, createdNew);
                }

                // TODO Constant!
                if (error == 3)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(m_LocalPath));
                }
                else if (error != 2)  // Not found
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

                string fullPath = @"\\?\" + PathExt.CanonicalizePhysicalPath(m_LocalPath + ".tmp");

                // TODO: Use size hint?
                IntPtr payload = PInvoke.Windows.NativeMethods.CreateFile(fullPath, PInvoke.Windows.NativeMethods.EFileAccess.GenericRead | PInvoke.Windows.NativeMethods.EFileAccess.GenericWrite | NativeMethods.EFileAccess.Delete, PInvoke.Windows.NativeMethods.EFileShare.Read | PInvoke.Windows.NativeMethods.EFileShare.Write | NativeMethods.EFileShare.Delete, IntPtr.Zero, PInvoke.Windows.NativeMethods.ECreationDisposition.CreateAlways, PInvoke.Windows.NativeMethods.EFileAttributes.Normal, IntPtr.Zero);

                temporaryHandle = new SafeFileHandle(payload, true);
                createdNew = true;

                int error = Marshal.GetLastWin32Error();

                if (temporaryHandle.IsInvalid)
                {
                    Debugger.Break();
                }

                return (temporaryHandle, createdNew);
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

        // TODO: Disposal needs to be ref-safe!!
        private bool disposedValue;

        protected override void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    m_FileHandle?.Dispose();
                    m_FileHandle = null;
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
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

        public void NotifyIoComplete(SafeFileHandle handle, ulong totalBytesWritten, bool ioResult)
        {
            // Do nothing here, let the completion be handled in driving method
            // #error TODO: ^ is bullshit, there may not be a driving method necessarily
            if (ioResult == false)
            {
                throw new NotImplementedException();
            }

            ManualResetEvent? waitHandle;

            bool res = WW.VV.Content.Perforce.ContentServer.PInvoke.Windows.NativeMethods.GetFileSizeEx(handle.DangerousGetHandle(), out long length);

            lock (HandleLock)
            {
                waitHandle = m_StreamingProgressEvent;

                // TODO: only if "ok"?
                m_FileBytesReceived = ulong.MaxValue;
                m_FileAvailableLocally = true;
                m_DownloadNecessary = false;
                m_StreamFileTask = null;

                m_FileLength123 = (ulong)length;
            }

            waitHandle?.Set();

            string fileName = Path.GetFileName(m_LocalPath);
            string fullPath = @"\\?\" + PathExt.CanonicalizePhysicalPath(m_LocalPath);

#warning TODO: Need to allocate the path buffer dynamically!!!
            NativeMethods2.FileInformation info = new();

            info.FILE_RENAME_INFO.ReplaceIfExists = false;
            info.FILE_RENAME_INFO.RootDirectory = IntPtr.Zero;
            info.FILE_RENAME_INFO.FileNameLength = (uint)(fullPath.Length * 2);
            info.FILE_RENAME_INFO.FileName = fullPath;

            bool xres = NativeMethods2.SetFileInformationByHandle(handle, NativeMethods2.FileInformationClass.FileRenameInfo, ref info, Marshal.SizeOf(info));
            int lastError = Marshal.GetLastWin32Error();

            System.Diagnostics.Debug.Assert(xres);

            m_Logger.LogDebug("StreamContentToLocalFileViaService: {path}, delete flag unset", this.m_LocalPath);


            // throw new NotImplementedException();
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

            NativeMethods.FlushFileBuffers(handle.DangerousGetHandle());
        }

        class LocalStreamingContext: IFileStreamingClient
        {
            public SafeFileHandle Handle { get; init; }

            public DepotObjectHandle TypedHandle { get; init; }

            public FullFileAccessContext Owner { get; init; }
            public bool Verbose => false;

            public void HandleExtentWrite(StreamingRequestExtent value, byte[] bytes, int bytesWritten)
            {
                Owner.HandleExtentWrite(value, bytes, bytesWritten);
            }

            public void NotifyIoComplete(ulong totalBytesWritten, bool ioResult)
            {
                Owner.NotifyIoComplete(Handle, totalBytesWritten, ioResult);

                // TODO: This should release the handle ref!?
            }

            public void NotifyWrittenOffset(ulong notifyWriteOffset)
            {
                Owner.NotifyWrittenOffset(notifyWriteOffset);
            }

            public bool PerformIo(IWriteCallback writeCallback, ulong? offset, ulong? length)
            {
                return Owner.m_Owner.Api.PrintDepotFileToCallback(TypedHandle.ConnectionConfiguration, TypedHandle.DepotPath, TypedHandle.Changelist, writeCallback, offset, length, isShelve: true);
            }
        }
#endregion
    }
}
