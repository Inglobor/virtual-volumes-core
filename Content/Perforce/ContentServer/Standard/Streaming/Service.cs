using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common.OpSync.Generic;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist;

namespace WW.VV.Content.Perforce.ContentServer.Standard.Streaming
{
    /// <summary>
    /// Provides concurrent streaming with control over number of concurrent pending requests.
    /// </summary>
    internal class Service: IDisposable
    {
        public const int DefaultBlockWriteLength = 16 * 1024;
        public const int MaximumNumberOfWriteContexts = 8 * 16;
        public const int MaximumNumberOfWorkers = 8;

        private CancellationTokenSource m_CancellationTokenSource = new();

        private IContentApi m_ServerApi;

        internal IContentApi Api => m_ServerApi;


        /// <summary>
        /// Holds new requests to be passed to streaming worker.
        /// </summary>
        private readonly ThreadSafeFifoQueue<StreamingRequest> m_StreamingQueue = new();

        private readonly ThreadSafeFifoQueue<WriteContext> m_WriteQueue = new();
        private readonly ThreadSafeFifoQueue<WriteContext> m_IdleWriteContexts = new();
        private int m_TotalWriteContextsCreated = 0;
        private bool disposedValue;
        private readonly ManualResetEventSlim m_IncomingRequestEvent = new(false);
        private readonly ManualResetEventSlim m_IncomingWriteRequestEvent = new(false);
        private readonly ManualResetEventSlim m_FreeWriteContextEvent = new(false);

        private readonly List<StreamingWorkerThreadContext> m_StreamingWorkers = new();
        private readonly List<WriteWorkerThreadContext> m_WriteWorkers = new();

        public ILogger Logger { get; init; } 

        public Service(IContentApi serverApi, ILogger logger)
        {
            Logger = logger;
            m_ServerApi = serverApi;

            for (int i = 0; i < MaximumNumberOfWorkers; ++i)
            {
                m_StreamingWorkers.Add(new(this));
                m_WriteWorkers.Add(new(this));
            }
        }

        public StreamingRequestExtent Align(StreamingRequestExtent extent)
        {
            throw new NotImplementedException();
        }

        public IStreamingRequestContext StreamContent(IFileStreamingClient fileAccessContext, StreamingRequestExtent? extent = null)
        {
            StreamingRequest request = new() { FileAccessContext = fileAccessContext, Extent = extent };

            m_StreamingQueue.Enqueue(request);
            m_IncomingRequestEvent.Set();

            return request;
        }

        internal StreamingRequest? WaitForStreamingRequest()
        {
            while (m_CancellationTokenSource.IsCancellationRequested == false)
            {
                StreamingRequest? request = m_StreamingQueue.Dequeue();

                if (request != null)
                {
                    return request;
                }

                // TODO: Large value for debug, to notice stalls in case..
                try
                {
                    if (m_IncomingRequestEvent.Wait(TimeSpan.FromMilliseconds(100000), m_CancellationTokenSource.Token))
                    {
                        m_IncomingRequestEvent.Reset();
                    }
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
            }

            return null;
        }

        /// <summary>
        /// Waits for a free write context.
        /// </summary>
        internal WriteContext? WaitForWriteContext()
        {
            while (m_CancellationTokenSource.IsCancellationRequested == false)
            {
                WriteContext? request = m_IdleWriteContexts.Dequeue();

                if (request != null)
                {
                    request.Clear();

                    return request;
                }

                if (Interlocked.Increment(ref m_TotalWriteContextsCreated) <= MaximumNumberOfWriteContexts)
                {
                    return new();
                }

                Interlocked.Decrement(ref m_TotalWriteContextsCreated);

                // TODO: Large value for debug, to notice stalls in case..
                try
                {
                    if (m_FreeWriteContextEvent.Wait(TimeSpan.FromMilliseconds(100000), m_CancellationTokenSource.Token))
                    {
                        m_FreeWriteContextEvent.Reset();
                    }
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
            }

            return null;
        }

        /// <summary>
        /// Queues new request for content write.
        /// </summary>
        internal void QueueContextForWrite(WriteContext writeContext)
        {
            m_WriteQueue.Enqueue(writeContext);
            m_IncomingWriteRequestEvent.Set();
        }

        /// <summary>
        /// Waits for a write request to be written.
        /// </summary>
        /// <returns></returns>
        internal WriteContext? WaitForWriteRequest()
        {
            while (true)
            {
                WriteContext? request = m_WriteQueue.Dequeue();

                if (request != null)
                {
                    return request;
                }

                // TODO: Large value for debug, to notice stalls in case..
                try
                {
                    // TODO: `m_CancellationTokenSource`-based throws `OperationCanceledException`, not sure I want _that_
                    if (m_IncomingWriteRequestEvent.Wait(TimeSpan.FromMilliseconds(100000), m_CancellationTokenSource.Token))
                    {
                        m_IncomingWriteRequestEvent.Reset();
                    }
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
            }
        }

        internal void ReleaseWriteRequest(WriteContext request)
        {
            m_IdleWriteContexts.Enqueue(request);
            m_FreeWriteContextEvent.Set();
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    m_CancellationTokenSource.Cancel();
                    m_CancellationTokenSource.Dispose();

                    // TODO: dispose managed state (managed objects)

                    foreach (var worker in m_StreamingWorkers)
                    {
                        worker.Dispose();
                    }

                    foreach (var worker in m_WriteWorkers)
                    {
                        worker.Dispose();
                    }
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~Service()
        // {
        //     // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        //     Dispose(disposing: false);
        // }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }

    interface IQueueable<T> where T: IQueueable<T>
    {
        T? Next { get; set; }
    }
    interface IQueueable2<T> where T : IQueueable2<T>
    {
        T? Next2 { get; set; }
    }


    class ThreadSafeFifoQueue<T> where T: IQueueable<T>
    {
        private T? m_Head;
        private T? m_Tail;
        private readonly object m_Lock = new object();

        /// <summary>
        /// Adds element to the end of the queue.
        /// </summary>
        public void Enqueue(T element)
        {
            lock (m_Lock)
            {
                if (m_Head == null)
                {
                    m_Head = element;
                    m_Tail = element;
                }
                else
                {
                    m_Tail!.Next = element;
                    m_Tail = element;
                }
            }
        }

        public T? Dequeue()
        {
            T element;

            lock (m_Lock)
            {
                if (m_Head == null)
                {
                    return default;
                }

                element = m_Head;

                if (m_Head.Next == null)
                {
                    m_Head = default;
                    m_Tail = default;
                }
                else
                {
                    m_Head = m_Head.Next;
                }
            }

            element.Next = default;

            return element;
        }
    }

    /// <summary>
    /// Request to stream content for given file access context.
    /// </summary>
    class StreamingRequest: IQueueable<StreamingRequest>, IStreamingRequestContext
    {
        public IFileStreamingClient? FileAccessContext { get; set; }
        public StreamingRequestExtent? Extent { get; set; }

        public StreamingRequest? Next { get; set; }

        private volatile int m_StreamingComplete = 0;
        private volatile int m_StreamingFailed = 0;
        private ulong m_TotalBytesWritten;
        private ulong m_WriteMark = 0;
        private HashSet<WriteContext> m_PendingWrites = new();
        private readonly object m_Lock = new();

        private readonly ManualResetEventSlim m_CompletionEvent = new(false);

        internal void OnStreamingComplete(bool streamResult, ulong totalBytesWritten)
        {
            lock (m_Lock)
            {
                m_StreamingComplete = 1;
                m_StreamingFailed = streamResult ? 0 : 1;
                m_TotalBytesWritten = totalBytesWritten;

                if (m_PendingWrites.Any())
                {
                    return;
                }
            }

            OnIoComplete();
        }

        private void OnIoComplete()
        {
            ulong totalBytesWritten;
            int streamingFailed;

            lock (m_Lock)
            {
                totalBytesWritten = m_TotalBytesWritten;
                streamingFailed = m_StreamingFailed;
            }

            FileAccessContext!.NotifyIoComplete(m_TotalBytesWritten, streamingFailed == 0);
            m_CompletionEvent.Set();
            FileAccessContext = null;
        }

        /// <summary>
        /// Registers a write context as servicing this request.
        /// </summary>
        internal void RegisterWriteContext(WriteContext context)
        {
            lock (m_Lock)
            {
                m_PendingWrites.Add(context);
            }
        }

        /// <summary>
        /// Unregisters the write context upon its completion.
        /// </summary>
        internal void OnWriteContextComplete(WriteContext context)
        {
            bool stillPending = false;
            ulong notifyWriteOffset = 0;
            IFileStreamingClient? notifyTarget = null;

            lock (m_Lock)
            {
                m_PendingWrites.Remove(context);

                if (m_PendingWrites.Any())
                {
                    ulong minOffset = m_PendingWrites.Min(c => c.Extent!.Value.Offset)!;

                    m_WriteMark = minOffset;
                }
                else
                {
                    m_WriteMark = context.Extent!.Value.EndOffset;
                }

                stillPending = (m_PendingWrites.Any() || (m_StreamingComplete == 0));
                notifyWriteOffset = m_WriteMark;
                notifyTarget = FileAccessContext;
            }

            // Note that due to concurrency I can notify offsets out of order
            notifyTarget!.NotifyWrittenOffset(notifyWriteOffset);

            if (stillPending)
            {
                return;
            }

            // Not pending anymore
            OnIoComplete();
        }

        public bool WaitForCompletion(TimeSpan? timeout = null)
        {
            m_CompletionEvent.Wait();

            return true;
        }
    }

    /// <summary>
    /// Request to write block of streamed data back to requesting file access context.
    /// </summary>
    class WriteContext: IQueueable<WriteContext>
    {
        public StreamingRequest? SourceRequest { get; set; }
        public StreamingRequestExtent? Extent { get; set; }

        public byte[] Bytes { get; set; } = new byte[Service.DefaultBlockWriteLength];

        private int m_WriteOffset = 0;

        // TODO: This needs lock, likely
        public int BytesWritten => m_WriteOffset;

        public WriteContext? Next { get; set; }
        public bool BufferFull => (m_WriteOffset >= Bytes.Length);
        public bool BufferEmpty => (m_WriteOffset == 0);

        /// <summary>
        /// Copies data pointed to by the input buffer to write offset of the internal buffer.
        /// </summary>
        /// <param name="buffer">Input buffer.</param>
        /// <param name="inputOffset">Offset in the input buffer to start copying from.</param>
        /// <param name="length">Maximum number of bytes to copy from input buffer.</param>
        /// <param name="bytesWritten">Actual number of bytes copied from input buffer.</param>
        internal void CopyData(nint buffer, int inputOffset, int length, out int bytesWritten)
        {
            int capacity = Bytes.Length - m_WriteOffset;
            int bytesToWrite = Math.Min(capacity, length);

            System.Runtime.InteropServices.Marshal.Copy(buffer + inputOffset, Bytes, m_WriteOffset, bytesToWrite);
            m_WriteOffset += bytesToWrite;

            bytesWritten = bytesToWrite;
        }

        /// <summary>
        /// Copies data pointed to by the input buffer to write offset of the internal buffer, and expands LFs to CRLFs.
        /// </summary>
        /// <param name="buffer">Input buffer.</param>
        /// <param name="inputOffset">Offset in the input buffer to start copying from.</param>
        /// <param name="length">Maximum number of bytes to copy from input buffer.</param>
        /// <param name="bytesWritten">Actual number of bytes copied from input buffer.</param>
        /// <param name="flushLf">There's a leftover LF to be flushed beyond current byte written.</param>
        internal void CopyDataWithExpand(nint buffer, int inputOffset, int length, out int bytesWritten, out bool flushLf)
        {
            bytesWritten = 0;
            flushLf = false;

            int capacity = Bytes.Length - m_WriteOffset;

            unsafe
            {
                var span = new ReadOnlySpan<byte>((void*)(buffer + inputOffset), length);

                while ((bytesWritten < length) && (capacity > 0))
                {
                    byte current = span[bytesWritten];

                    if (flushLf)
                    {
                        // Push in LF
                        Bytes[m_WriteOffset++] = (byte)'\n';
                        flushLf = false;
                        capacity--;
                    }
                    else if (current == '\n')
                    {
                        // Push in CR
                        Bytes[m_WriteOffset++] = (byte)'\r';
                        bytesWritten++;
                        flushLf = true;
                        capacity--;
                    }
                    else
                    {
                        // Push in the char
                        Bytes[m_WriteOffset++] = current;
                        bytesWritten++;
                        capacity--;
                    }
                }
            }
        }

        internal void Clear()
        {
            m_WriteOffset = 0;
        }

        internal void WriteLf()
        {
            Bytes[m_WriteOffset++] = (byte) '\n';
        }
    }

    class StreamingWorkerThreadContext
    {
        private readonly Service m_Owner;
        private readonly Thread m_Thread;
        //private readonly ManualResetEventSlim m_Monitor = new();

        public StreamingWorkerThreadContext(Service owner)
        {
            m_Owner = owner;

            m_Thread = new(WorkLoop)
            {
                Name = "P4 content server streaming service worker (streaming)"
            };
            m_Thread.Start();
        }

        private void WorkLoop()
        {
            while (true)
            {
                StreamingRequest? request = m_Owner.WaitForStreamingRequest();

                if (request == null)
                {
                    // Owner cancelled -> exit
                    return;
                }

                HandleSingleStreamingRequest(request);
            }
        }

        private void HandleSingleStreamingRequest(StreamingRequest request)
        {
            #warning TODO: I should be doing the IO in context/source request perhaps - to allow for context-specific IO implementation
            var handle = request.FileAccessContext!.TypedHandle;
            InternalWriteHelper writeHelper = new(m_Owner, request, request.FileAccessContext.Verbose);

            if (request.FileAccessContext.Verbose)
            {
                m_Owner.Logger.LogWarning("Streaming worker: streaming file '{File}' off server '{Server}' ({Offset}+{Length})", handle.DepotPath, handle.ConnectionConfiguration.ServerAddress, request.Extent?.Offset, request.Extent?.Length);
            }

            bool streamResult = request.FileAccessContext!.PerformIo(writeHelper, request.Extent?.Offset, request.Extent?.Length);

            //bool streamResult = m_Owner.Api.PrintDepotFileToCallback(handle.ConnectionConfiguration.ServerAddress, handle.ConnectionConfiguration.User, null, handle.DepotPath, handle.Revision, writeHelper, request.Extent?.Offset, request.Extent?.Length);

            if (streamResult == false)
            {
                m_Owner.Logger.LogWarning("Streaming worker: failed to stream file '{File}' off server '{Server}' ({Offset}+{Length})", handle.DepotPath, handle.ConnectionConfiguration.ServerAddress, request.Extent?.Offset, request.Extent?.Length);
            }

            writeHelper.FlushWriteContext(streamResult);
            request.OnStreamingComplete(streamResult, writeHelper.TotalBytesWritten);

            // Done - as far as streaming is concerned (there may be writes pending though).
        }

        // TODO: Proper disposal
        internal void Dispose()
        {
            m_Thread.Join();
        }

        class InternalWriteHelper : IWriteCallback
        {
            private readonly Service m_Owner;
            private StreamingRequest m_Request;
            private WriteContext? m_CurrentWriteContext;
            private bool m_HasIoError = false;
            private ulong m_TotalBytesWritten;

            public ulong TotalBytesWritten => m_TotalBytesWritten;

            private bool m_Verbose;

            public InternalWriteHelper(Service owner, StreamingRequest request, bool verbose = false)
            {
                m_Owner = owner;
                m_Request = request;

                m_Verbose = verbose;
            }

            private WriteContext? GetWriteContext()
            {
                if (m_CurrentWriteContext == null)
                {
                    var context = m_Owner.WaitForWriteContext();

                    if (context != null)
                    {
                        context.SourceRequest = m_Request;
                        context.Extent = new StreamingRequestExtent() { Offset = m_TotalBytesWritten, Length = (uint) context.Bytes.Length };
                        m_CurrentWriteContext = context;
                    }
                    else
                    {
                        m_HasIoError = true;
                    }
                }

                return m_CurrentWriteContext;
            }

            public void FlushWriteContext(bool ioResult)
            {
                if (m_Verbose)
                {
                    // m_Owner.Logger.LogInformation("InternalWriteHelper: {Res}", ioResult);
                }

                if (m_CurrentWriteContext == null)
                {
                    if (m_Verbose)
                    {
                        m_Owner.Logger.LogInformation("InternalWriteHelper: Flush: no ctx");
                    }

                    // This can happen for zero-sized file when no context is established.
                    return;
                }

                if (m_CurrentWriteContext.BufferEmpty)
                {
                    throw new InvalidOperationException("I should never construct write context without data to push into");
                }

                if (ioResult)
                {
                    if (m_Verbose)
                    {
                        // m_Owner.Logger.LogInformation("InternalWriteHelper: Flush: {Bytes} written for this ctx, current total is {Ttoal}", m_CurrentWriteContext.BytesWritten, m_TotalBytesWritten);
                    }

                    m_TotalBytesWritten += (ulong) m_CurrentWriteContext.BytesWritten;

                    m_Request.RegisterWriteContext(m_CurrentWriteContext);
                    m_Owner.QueueContextForWrite(m_CurrentWriteContext);
                }
                else
                {
                    throw new NotImplementedException("TODO: What do I want to do here?");
                }

                m_CurrentWriteContext = null;
            }

            public void ProcessData(nint buffer, int length, bool expandLfToCrLf, bool writeFromBeginning)
            {
                if (m_Verbose)
                {
                    // m_Owner.Logger.LogInformation("InternalWriteHelper: proessing {Len} bytes", length);
                }

                if (m_HasIoError)
                {
                    if (m_Verbose)
                    {
                        m_Owner.Logger.LogWarning("InternalWriteHelper: IO error!");
                    }

                    return;
                }

                if (writeFromBeginning)
                {
                    m_TotalBytesWritten = 0;

                    if (m_CurrentWriteContext != null)
                    {
                        m_CurrentWriteContext.Extent = new StreamingRequestExtent() { Offset = m_TotalBytesWritten, Length = (uint)m_CurrentWriteContext.Bytes.Length };
                        m_CurrentWriteContext.Clear();
                    }
                }

                int totalBytesWritten = 0, remainingLength = length;
                bool flushLf = false;

                while ((remainingLength > 0) || (flushLf == true))
                {
                    WriteContext? context = GetWriteContext();

                    if (context == null)
                    {
                        if (m_Verbose)
                        {
                            m_Owner.Logger.LogWarning("InternalWriteHelper: no context!");
                        }

                        return;
                    }

                    if (context.BufferFull)
                    {
                        throw new InvalidOperationException("This should never happen");
                    }

                    if (flushLf)
                    {
                        if (m_Verbose)
                        {
                            m_Owner.Logger.LogWarning("InternalWriteHelper: CRLF");
                        }

                        context.WriteLf();
                        flushLf = false;
                        // totalBytesWritten += bytesWritten;
                    }
                    else
                    {
                        int bytesWritten;

                        if (expandLfToCrLf)
                        {
                            context.CopyDataWithExpand(buffer, totalBytesWritten, remainingLength, out bytesWritten, out flushLf);
                        }
                        else
                        {
                            context.CopyData(buffer, totalBytesWritten, remainingLength, out bytesWritten);
                        }

                        if (m_Verbose)
                        {
                            // m_Owner.Logger.LogInformation("InternalWriteHelper: {Bytes} ({Crlf})!", bytesWritten, expandLfToCrLf);
                        }

                        totalBytesWritten += bytesWritten;
                        remainingLength -= bytesWritten;
                    }

                    if (context.BufferFull)
                    {
                        FlushWriteContext(true);
                    }
                }
            }
        }
    }

    class WriteWorkerThreadContext
    {
        private readonly Service m_Owner;
        private readonly Thread m_Thread;
        //private readonly ManualResetEventSlim m_Monitor = new();

        public WriteWorkerThreadContext(Service owner)
        {
            m_Owner = owner;

            m_Thread = new(WorkLoop)
            {
                Name = "P4 content server streaming service worker (writes)"
            };
            m_Thread.Start();
        }

        private void WorkLoop()
        {
            while (true)
            {
                WriteContext? request = m_Owner.WaitForWriteRequest();

                if (request == null)
                {
                    // Owner cancelled -> exit
                    return;
                }

                HandleSingleWriteRequest(request);
            }
        }

        private void HandleSingleWriteRequest(WriteContext request)
        {
            request.SourceRequest!.FileAccessContext!.HandleExtentWrite(request.Extent!.Value, request.Bytes, request.BytesWritten);
            request.SourceRequest.OnWriteContextComplete(request);

            m_Owner.ReleaseWriteRequest(request);
        }

        // TODO: Proper disposal
        internal void Dispose()
        {
            m_Thread.Join();
        }
    }

    internal struct StreamingRequestExtent
    {
        public ulong Offset { get; init; }
        public ulong Length { get; init; }
        public ulong EndOffset => Offset + Length;
    }

    /// <summary>
    /// Represents streaming request for client purposes.
    /// </summary>
    interface IStreamingRequestContext  // : IDisposable ?
    {
        /// <summary>
        /// Waits for completion of the streaming request.
        /// </summary>
        /// <param name="timeout"></param>
        /// <returns></returns>
        bool WaitForCompletion(TimeSpan? timeout = null);
    }


}
