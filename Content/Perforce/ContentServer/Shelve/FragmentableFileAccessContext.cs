using Microsoft.Win32.SafeHandles;
using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Runtime.InteropServices;
using WW.VV.Common.OpSync.Generic2;
using WW.VV.Content.Perforce.ContentServer.Standard.Streaming;
using System;
using System.Reflection.Metadata;
using WW.VV.Content.Perforce.ContentServer.PInvoke.Windows;
using static WW.VV.Content.Perforce.ContentServer.PInvoke.Windows.NativeMethods;
using System.Runtime.CompilerServices;
using WW.VV.Content.Perforce.Api.Managed;

namespace WW.VV.Content.Perforce.ContentServer.Shelve
{
    /// <summary>
    /// Represents access context for a file, including streaming in. The file can be fragmented.
    /// </summary>
    /// <remarks>
    /// There should be an invariant for references - do not close handle if there are refs being held (except for the "caller/closer").
    /// 
    /// Note that refs here do NOT denote lifetime but rather clients (or TODO: I could use them for lifetime where framework holds a ref too, if it makes sense).
    /// 
    /// There are two modes for the handle/content: either the file exists using its full proper name in which case it is assumed to be fully downloaded; or the file exists in %full name%.frag or such and it is expected a file %full name%.idx exists as well. Latter contains entries for every 4 kB block of the source file where entry = 1 byte with semantics of "high 1 bit set = the block is downloaded; next bit set = the block is all zeroes.". When reading, if reading full file proceed as usual; if reading frag one consult index and issue download if needed.
    /// </remarks>
    class FragmentableFileAccessContext : FileAccessContextBase, IRefcountable, IDisposable, IFileContentProvider<StandardContentServerRequestContext>
    {
        private string m_LocalPath;
        private Server m_Owner;

        private DepotObjectHandle m_TypedHandle;
        private readonly ILogger m_Logger;

        public DepotObjectHandle TypedHandle => m_TypedHandle;

        public FragmentableFileAccessContext(Server server, string localPath, DepotObjectHandle typedHandle, ILogger logger)
        {
            m_Logger = logger;

            // TODO: Require canonicalized already!
            m_LocalPath = CanonicalizePath(localPath);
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
        /// No op for this content mode.
        /// </summary>
        public override bool EnsureContent(StandardContentServerRequestContext requestContext, ulong offset, ulong length)
        {
            // Ensure does nothing in fragmented mode
            return true;
        }

        /*
        private bool StreamContent(Context0 requestContext, ulong offset, ulong length)
        {
            WaitHandle? streamingWaitHandle = null;
            ulong desiredOffset = offset + length;

            // Begin streaming the file
            Task<bool>? taskToStart = null;

            // TODO: streamingWaitHandle should actually be a context so I can release it once it is not needed anymore (and I understand _when_ is this 'I don't need it anymore' ~ via refs)

            try
            {
                lock (HandleLock)
                {
                    if (m_DownloadNecessary == false)
                    {
                        // Download completed in the meantime?
                        return true;
                    }

                    if (m_StreamFileTask == null)
                    {
                        // TODO: Like this?
                        taskToStart = m_StreamFileTask = new Task<bool>(() => StreamContentToLocalFile(requestContext).Result);
                        // TODO Not sure this is the best type of event, I need something which will release all waiting clients when set and then will reset to blocked.
                        streamingWaitHandle = m_StreamingProgressEvent = new ManualResetEvent(false);
                    }
                    else
                    {
                        streamingWaitHandle = m_StreamingProgressEvent;
                    }
                }
            }
            catch
            {
                // TODO Lock? Scope of the try-catch?
                m_IoError = true;

                return false;
            }

            Debug.Assert(streamingWaitHandle != null);

            taskToStart?.Start();

            // Wait for the sufficient part of the file to be streamed in
            while (true)    // TODO Really?
            {
                lock (HandleLock)
                {
                    if (m_FileBytesReceived >= desiredOffset)
                    {
                        return true;
                    }

                    // TODO: There should be generic "io error" done here instead!!
                    if (taskToStart?.IsFaulted == true)
                    {
                        return false;
                    }
                }

                streamingWaitHandle.WaitOne(100);
            }
        }*/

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
            FragmentedHandleGetResult? handle = GetFileHandleWithRef(requestContext);

            if (handle == null)
            {
                // Failed to acquire the handle.
                return new ReadResult() { Result = false };
            }

            if (handle.Mode == ContentMode.FullFile)
            {
                // Full file has been streamed in already, just read the extent
                return new ReadResult() { Result = true, BytesRead = (uint)ReadIntern(buffer, offset, length, handle.ContentH) };
            }
            else if (handle.Mode == ContentMode.None)
            {
                return new ReadResult() { Result = false };
            }
            else
            {
                // Fragmented mode -- query index to see whether the content is in
                return ReadContentInFragmentedMode(requestContext, buffer, offset, length, handle);
            }
        }

        /// <summary>
        /// Represents load status of an index block.
        /// </summary>
        class FragmentIndexBlockLoadContext
        {
            private DateTime m_SlidingExpirationTime = DateTime.MinValue;
            private static readonly TimeSpan s_ExpirationWindowLength = TimeSpan.FromSeconds(60);

            protected void ExtendExpiration()
            {
                // TODO: Use just ticks and/or some Interlocked?
                m_SlidingExpirationTime = DateTime.UtcNow.Add(s_ExpirationWindowLength);
            }

            protected bool IsExpired(DateTime timestamp)
            {
                return (m_SlidingExpirationTime < timestamp);
            }

            /// <summary>
            /// Length of single index block, in bytes.
            /// </summary>
            public const uint IndexBlockLength = 4096;

            /// <summary>
            /// Length of single IO block (smallest size considered for cache loads).
            /// </summary>
            public const uint IoBlockLength = 4096;

            /// <summary>
            /// Number of index entries per block (2 bits per entry).
            /// </summary>
            public const uint EntriesPerBlock = 4096 * 4;

            /// <summary>
            /// Length of file span covered by single index block.
            /// </summary>
            public const ulong FileLengthPerIndexBlock = EntriesPerBlock * IoBlockLength;

            public bool IsLoaded { get; set; }
            public bool IsLoadPending { get; set; }

            public ulong BlockIndex { get;set; }
            public ulong FileExtentStartOffset => BlockIndex * FileLengthPerIndexBlock;
            public ulong FileExtentEndOffset => (BlockIndex + 1) * FileLengthPerIndexBlock;

            public byte[] Bytes { get; set; } = new byte[IndexBlockLength];

            public ControlContext<object>? ControlContext { get;set; } = null;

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
            /// Number of bytes which are considered _valid_ following last IO operation. This could typically be number of bytes read from a file or high-water mark for incoming index writes.
            /// </summary>
            public uint ValidIndexBytes { get; internal set; }

            internal IoBlockIndexStatus GetStatusForFileOffset(ulong offset)
            {
                ulong localOffset = offset - BlockIndex * FileLengthPerIndexBlock;
                uint logicalSlot = (uint) (localOffset / IoBlockLength);
                uint byteIdx = logicalSlot / 4, byteOff = logicalSlot & 3;

                return (IoBlockIndexStatus) ((Bytes[byteIdx] >> (byte) (byteOff + byteOff)) & 3);
            }

            internal (bool available, IoBlockIndexStatus2[]? statuses, ulong alignedAvailableLength) GetStatusForRange(ulong startOffset, uint blockSize)
            {
                IoBlockIndexStatus2[] statuses = new IoBlockIndexStatus2[FragmentableFileAccessContext.Align(blockSize + IoBlockLength - 1, IoBlockLength) / IoBlockLength];

                int index = 0;
                ulong currentOffset = startOffset;
                ulong endOffset = startOffset + blockSize;
                ulong alignedAvailableLength = 0;

                while (currentOffset < endOffset)
                {
                    IoBlockIndexStatus2 status = new() { Flags = GetStatusForFileOffset(currentOffset) };

                    if (status.StreamedIn == false)
                    {
                        if (status.EOF)
                        {
                            // I'm at the end, confirmed -> skip the rest
                            statuses[index++] = status;

                            return (true, statuses, alignedAvailableLength);
                        }

                        return (false, null, alignedAvailableLength);
                    }

                    statuses[index++] = status;
                    currentOffset += IoBlockLength;
                    alignedAvailableLength += IoBlockLength;
                }

                return (true, statuses, alignedAvailableLength);
            }

            internal void SetStatusForFileOffset(FragmentableFileAccessContext owner, ulong offset, bool nonZero, bool eof)
            {
                owner.m_Logger.LogInformation("SetStatusForFileOffset: {path}: {offset}, {nonZero}, {eof}", owner.m_LocalPath, offset, nonZero, eof);

                ulong localOffset = offset - BlockIndex * FileLengthPerIndexBlock;
                uint logicalSlot = (uint)(localOffset / IoBlockLength);
                uint byteIdx = logicalSlot / 4, byteOff = logicalSlot & 3;

                byte mask = (byte) (eof ? IoBlockIndexStatus.EOF : (nonZero ? (IoBlockIndexStatus.NonZero | IoBlockIndexStatus.StreamedIn) : IoBlockIndexStatus.StreamedIn));
                byte maskVal = (byte) (mask << (byte)(byteOff + byteOff));

                Bytes[byteIdx] |= maskVal;

                OnWrite();
            }

            internal MaintenanceAction CheckForMaintenance(bool terminalMaintenance)
            {
                if (terminalMaintenance || ((GetRefs() == 0) && IsExpired(DateTime.UtcNow)))
                {
                    // TODO: Only flush if there are changes in this session - use `m_Version`?
                    return (MaintenanceAction.Flush | MaintenanceAction.Remove);
                }

                return MaintenanceAction.None;
            }

            internal UsageToken GetToken()
            {
                return new UsageToken(GetRefs(), GetVersion());
            }

            internal void Flush(StandardContentServerRequestContext requestContext, SafeFileHandle handle)
            {
                RandomAccess.Write(handle, this.Bytes.AsSpan(), (long)this.BlockIndex * FragmentIndexBlockLoadContext.IndexBlockLength);
            }
        }

        class FragmentStreamingContext: IFileStreamingClient
        {
            private FragmentableFileAccessContext m_Owner;
            private ulong m_Offset;
            private SafeFileHandle m_TargetH;
            private FragmentIndexBlockLoadContext m_IdxH;

            public bool Verbose => false;

            public FragmentStreamingContext(FragmentableFileAccessContext owner, ulong offset, SafeFileHandle contentHandle, FragmentIndexBlockLoadContext indexHandle)
            {
                this.m_Owner = owner;
                this.m_Offset = offset;

                m_TargetH = contentHandle;
                m_IdxH = indexHandle;

                // TODO: Can't do this here as currently the construction != usage!
                //m_IdxH.AddRef();
            }

            public ControlContext<object>? ControlContext { get; set; } = null;
            public DepotObjectHandle TypedHandle => m_Owner.TypedHandle;

            public void NotifyIoComplete(ulong totalBytesWritten, bool ioResult)
            {
                m_Owner.OnStreamingSegmentIoComplete(this, m_IdxH, m_Offset, totalBytesWritten, ioResult);

                // TODO: Proper/better lifetime management for _this_ - "dispose" or alike
                m_IdxH.ReleaseRef();
                m_IdxH = null;
            }

            public void NotifyWrittenOffset(ulong notifyWriteOffset)
            {
                // TODO: When, how?
                // throw new NotImplementedException();
            }

            public void HandleExtentWrite(StreamingRequestExtent value, byte[] bytes, int bytesWritten)
            {
                //#error TODO: This is wrong, it is possible the IO is concurrent and `m_Offset` therefore cannot be used this way. I need to use the extent instead!!
                m_Owner.m_Logger.LogTrace("HandleExtentWrite: {path}: {offset}+{length} ({bytesWritten})", m_Owner.m_LocalPath, m_Offset + value.Offset, value.Length, bytesWritten);

                m_Owner.HandleExtentWrite2(bytes, bytesWritten, m_TargetH, m_IdxH, m_Offset + value.Offset);
            }

            public bool PerformIo(IWriteCallback writeCallback, ulong? offset, ulong? length)
            {
                return m_Owner.m_Owner.Api.PrintDepotFileToCallback(TypedHandle.ConnectionConfiguration, TypedHandle.DepotPath, TypedHandle.Changelist, writeCallback, offset, length, isShelve: true);
            }
        }

        private void OnStreamingSegmentIoComplete(FragmentStreamingContext request, FragmentIndexBlockLoadContext indexBlock, ulong offset, ulong bytesWritten, bool ioResult)
        {
            m_Logger.LogInformation("OnStreamingSegmentIoComplete: {path}: {offset}, {bytesWritten}; {ioResult}", m_LocalPath, offset, bytesWritten, ioResult);

            lock (m_IndexLock)
            {
                if (ioResult)
                {
                    ulong currentOffset = ((offset + bytesWritten + FragmentIndexBlockLoadContext.IoBlockLength - 1) / FragmentIndexBlockLoadContext.IoBlockLength) * FragmentIndexBlockLoadContext.IoBlockLength;

                    // TODO: Use member from `request` for the end offset here!
                    // TODO: Yes -- ^^ indicates I ignore "actual bytes received vs. expected" and just go for whatever arrives regardless the validity!!!

                    while (currentOffset < offset + IoStreamingBlockSize)
                    {
                        indexBlock.SetStatusForFileOffset(this, currentOffset, true, true);
                        currentOffset += FragmentIndexBlockLoadContext.IndexBlockLength;
                    }
                }
                // TODO? Else mark as failed or such?

                m_StreamingRequests.Remove(offset);
            }
        }

        [Flags]
        enum IoBlockIndexStatus
        {
            None = 0,
            StreamedIn = 1,
            NonZero = 2,
            EOF = NonZero
        }

        struct IoBlockIndexStatus2
        {
            public IoBlockIndexStatus Flags { get; init; }

            public bool EOF => ((Flags & IoBlockIndexStatus.EOF) == IoBlockIndexStatus.EOF);
            public bool StreamedIn => ((Flags & IoBlockIndexStatus.StreamedIn) == IoBlockIndexStatus.StreamedIn);
            public bool NonZero => ((Flags & IoBlockIndexStatus.NonZero) == IoBlockIndexStatus.NonZero);
        }

        private readonly object m_IndexLock = new();

        private Dictionary<ulong, FragmentIndexBlockLoadContext> m_IndexBlocks = new();
        private Dictionary<ulong, FragmentStreamingContext> m_StreamingRequests = new();

        internal static ulong Align(ulong value, uint baseA)
        {
            return ((value / baseA) * baseA);
        }

        const uint MinimalIoStreamingBlockSize = 64 * 1024;

        /// <summary>
        /// Size of streaming unit.
        /// </summary>
        const uint IoStreamingBlockSize = MinimalIoStreamingBlockSize;

        private ReadResult ReadContentInFragmentedMode(StandardContentServerRequestContext requestContext, byte[] buffer, ulong offset, ulong length, FragmentedHandleGetResult handle)
        {
            if (handle.IndexH == null)
            {
                return new ReadResult() { Result = false };
            }

            // Physical read start and end
            ulong overallReadStartOffset = offset;
            ulong overallReadEndOffset = offset + length;
            ulong overallReadLength = length;

            ulong overallReadOffset = offset;
            ulong overallRemainingReadLength = length;
            ulong overallBytesRead = 0;

            // Single loop iteration is the IO on range of single index block
            while (overallRemainingReadLength > 0)
            {
                System.Diagnostics.Debug.Assert(overallReadOffset + overallRemainingReadLength == overallReadEndOffset);
                System.Diagnostics.Debug.Assert(overallReadStartOffset + overallBytesRead == overallReadOffset);

                // Get index block for current read offset (may include wait)
                FragmentIndexBlockLoadContext? indexBlockContext = GetIndexBlock(requestContext, handle.IndexH, overallReadOffset);

                if (indexBlockContext == null)
                {
                    // IO error
                    return new ReadResult() { Result = false };
                }

                try
                {
                    // Determine extent of IO within current index block range
                    ulong extentReadStartOffset = overallReadStartOffset;
                    ulong extentReadEndOffset = Math.Min(overallReadEndOffset, indexBlockContext.FileExtentEndOffset);
                    ulong extentReadLength = extentReadEndOffset - extentReadStartOffset;

                    ulong extentReadOffset = extentReadStartOffset;
                    ulong extentRemainingReadLength = extentReadLength;
                    ulong extentBytesRead = 0;

                    // Single loop iteration is the range of overlap of index block and current (single) streaming block
                    while (extentRemainingReadLength > 0)
                    {
                        System.Diagnostics.Debug.Assert(extentReadOffset + extentRemainingReadLength == extentReadEndOffset);
                        System.Diagnostics.Debug.Assert(extentReadStartOffset + extentBytesRead == extentReadOffset);

                        // Determine the extent of streaming block
                        ulong streamingAlignedReadStartOffset = Align(extentReadOffset, IoStreamingBlockSize);
                        ulong streamingAlignedReadEndOffset = streamingAlignedReadStartOffset + IoStreamingBlockSize;

                        ulong streamingAlignedReadLength = Math.Min(streamingAlignedReadEndOffset, extentReadEndOffset) - extentReadOffset;

                        // Now lock the index and verify the index block contains records for all items
                        bool available;
                        IoBlockIndexStatus2[]? statuses;
                        FragmentStreamingContext? currentFragmentStreamingCtx = null;
                        FragmentStreamingContext newFragmentStreamingCtx = new(this, streamingAlignedReadStartOffset, handle.ContentH!, indexBlockContext);
                        bool streamingTheBlock = false, waitingForStreaming = false;
                        ControlContext<object> streamingCC = new();
                        ulong alignedAvailableLength;

                        lock (m_IndexLock)
                        {
                            (available, statuses, alignedAvailableLength) = indexBlockContext.GetStatusForRange(streamingAlignedReadStartOffset, IoStreamingBlockSize);

                            if (available == false)
                            {
                                if (m_StreamingRequests.TryGetValue(streamingAlignedReadStartOffset, out currentFragmentStreamingCtx))
                                {
                                    waitingForStreaming = true;
                                    currentFragmentStreamingCtx.ControlContext.RegisterForWait(streamingCC);
                                }
                                else
                                {
                                    streamingTheBlock = true;
                                    m_StreamingRequests[streamingAlignedReadStartOffset] = newFragmentStreamingCtx;
                                    newFragmentStreamingCtx.ControlContext = streamingCC;

                                    // TODO: Better control here!!!
                                    indexBlockContext.AddRef();
                                }
                            }
                        }

                        // If using pre-streamed content I need to validate the content read matches the expectations with respect to zeroed-out regions
                        bool validateIo = available;

                        if (available == false)
                        {
                            // Stream the block in or wait for its streaming to complete
                            if (streamingTheBlock)
                            {
                                var context = m_Owner.StreamingService.StreamContent(newFragmentStreamingCtx, new StreamingRequestExtent() { Offset = streamingAlignedReadStartOffset, Length = IoStreamingBlockSize });

                                context.WaitForCompletion();
                                streamingCC.Complete();
                            }
                            else
                            {
                                System.Diagnostics.Debug.Assert(waitingForStreaming);

                                streamingCC.Wait();
                            }

                            // TODO: I may have a streaming error pending here now (!)
                            // Ensure the index is now loaded
                            lock (m_IndexLock)
                            {
                                (available, statuses, alignedAvailableLength) = indexBlockContext.GetStatusForRange(streamingAlignedReadStartOffset, IoStreamingBlockSize);

                                if (available == false)
                                {
                                    // Streaming failed!
                                    return new ReadResult() { Result = false, BytesRead = (uint)overallBytesRead };
                                }
                            }
                        }

                        // Now it's granted all IO actually "completed" (or so) -> proceed with the read!
                        Span<byte> bytes = new Span<byte>(buffer, (int)overallBytesRead, (int)streamingAlignedReadLength);

                        int br = RandomAccess.Read(handle.ContentH, bytes, (long)extentReadOffset);

                        extentRemainingReadLength -= streamingAlignedReadLength;
                        extentReadOffset += streamingAlignedReadLength;
                        extentBytesRead += (uint)br;
                    }

                    overallRemainingReadLength -= extentReadLength;
                    overallReadOffset += extentReadLength;
                    overallBytesRead += extentBytesRead;
                }
                finally
                {
                    indexBlockContext.ReleaseRef();
                }
            }

            // TODO: support "EnsureIndexBlock" for "async" load

            return new ReadResult() { Result = true, BytesRead = (uint)overallBytesRead };
        }
        /*
        private ReadResult ReadContentInFragmentedMode1(Context0 requestContext, byte[] buffer, ulong offset, ulong length, FragmentedHandleGetResult handle)
        {
            if (handle.IndexH == null)
            {
                return new ReadResult() { Result = false };
            }

            ulong readStartOffset = offset, readEndOffset = offset + length;

            ulong currentStartOffset = readStartOffset;
            ulong remainingReadLength = length;

            // Single loop iteration is the IO on range of single index block
            while (remainingReadLength > 0)
            {
                // Ensure the corresponding IO is done or happening
                ulong streamingBlockOffset = Align(currentStartOffset, IoStreamingBlockSize);
                ulong indexBlockId = offset / FragmentIndexBlockLoadContext.FileLengthPerIndexBlock;

                // TODO Use cache
                ControlContext<object>? ccontext = new();

                FragmentStreamingContext? streamingContext = null;
                bool waitingForStreaming = false;
                bool waitingForIndexBlock = false, loadingIndexBlock = false;
                FragmentIndexBlockLoadContext? indexBlockContext;

                lock (m_IndexLock)
                {
                    if (m_StreamingRequests.TryGetValue(streamingBlockOffset, out streamingContext))
                    {
                        // Lucky! The block containing my data is being streamed -- means I can just wait for it to finish (as far as my desired end offset goes). No need to check the index.
                        streamingContext.ControlContext.RegisterForWait(ccontext);
                        waitingForStreaming = true;
                    }
                    else if (m_IndexBlocks.TryGetValue(indexBlockId, out indexBlockContext) == false)
                    {
                        indexBlockContext = new();
                        indexBlockContext.BlockIndex = indexBlockId;
                        indexBlockContext.IsLoaded = false;
                        indexBlockContext.IsLoadPending = false;
                        loadingIndexBlock = true;

                        indexBlockContext.ControlContext = ccontext;
                    }
                    else if (indexBlockContext.IsLoaded == false)
                    {
                        indexBlockContext.ControlContext.RegisterForWait(ccontext);
                        waitingForIndexBlock = true;
                    }
                    else
                    {
                        // TODO: "Add ref" to have means to keep this alive
                        // return indexBlockContext;
                    }
                }

                ulong safeReadEnd;

                if (waitingForStreaming)
                {
                    // TODO: Wait for offset only
                    ccontext.Wait();

                    // The content is streamed in, I can proceed with current IO block - ! all the way till the end of the streaming block/my end !
                    safeReadEnd = streamingBlockOffset + IoStreamingBlockSize;
                }
                else
                {
                    // I need to consult the index block.
#error TODO: What is the guaranty there's no race condition? I could still find "segment is not being streamed", load index, not see the entry in file, begin streaming while another does the same.



                    if (waitingForIndexBlock)
                    {

                    }
                }

                if (loading)
                {
                    Debug.Assert(attached);

                    Span<byte> bytes = new Span<byte>(indexBlockContext.Bytes, 0, (int)FragmentIndexBlockLoadContext.IndexBlockLength);
                    int indexBytesRead = RandomAccess.Read(indexHandle, bytes, (long)indexBlockId);

                    indexBlockContext.ValidIndexBytes = (uint)indexBytesRead;
                    indexBlockContext.IsLoaded = true;

                    ccontext.Complete(indexBlockContext);

                    return indexBlockContext;
                }
                else
                {
                    Debug.Assert(attached);

                    ccontext.Wait();

                    return ccontext.FetchResult() as FragmentIndexBlockLoadContext;
                }




                // Get index block for current read offset
                FragmentIndexBlockLoadContext? indexBlockContext = GetIndexBlock(requestContext, handle.IndexH, offset);

                if (indexBlockContext == null)
                {
                    return new ReadResult() { Result = false };
                }

                // Determine extent of IO within current index block range
                ulong extentReadStartOffset = readStartOffset;
                ulong extentReadEndOffset = Math.Min(readEndOffset, indexBlockContext.FileExtentEndOffset);
                ulong extentReadLength = extentReadEndOffset - extentReadStartOffset;

                ulong currentExtentReadOffset = extentReadStartOffset;
                ulong remainingExtentReadLength = extentReadLength;

                // Single loop iteration is the monotonic range of the index
                while (remainingExtentReadLength > 0)
                {
                    // TODO: I should probably lock the block & its load requests somehow to enforce consistency here
                    // Determine length of the monotonic range - bytes locally available
                    ulong currentReadIoBlockOffset = (currentExtentReadOffset / FragmentIndexBlockLoadContext.IoBlockLength) * FragmentIndexBlockLoadContext.IoBlockLength;
                    IoBlockIndexStatus currentReadIoBlockStatus = indexBlockContext.GetStatusForFileOffset(currentReadIoBlockOffset);
                    bool isIoBlockAvailable = ((currentReadIoBlockStatus & IoBlockIndexStatus.StreamedIn) == IoBlockIndexStatus.StreamedIn);









                }







            }












#error TODO

            // Lock the index lookup, check the index block load status, sync on pending load if any ~ use "EnsureIndexBlock"



            return new ReadResult() { Result = true, BytesRead = (uint)ReadIntern(buffer, offset, length, handle) };
        }

        private ReadResult ReadContentInFragmentedMode0(Context0 requestContext, byte[] buffer, ulong offset, ulong length, FragmentedHandleGetResult handle)
        {
            if (handle.IndexH == null)
            {
                return new ReadResult() { Result = false };
            }

            ulong readStartOffset = offset, readEndOffset = offset + length;
            ulong remainingReadLength = length;

            // Single loop iteration is the IO on range of single index block
            while (remainingReadLength > 0)
            {
                // Get index block for current read offset
                FragmentIndexBlockLoadContext? indexBlockContext = GetIndexBlock(requestContext, handle.IndexH, offset);

                if (indexBlockContext == null)
                {
                    return new ReadResult() { Result = false };
                }

                // Determine extent of IO within current index block range
                ulong extentReadStartOffset = readStartOffset;
                ulong extentReadEndOffset = Math.Min(readEndOffset, indexBlockContext.FileExtentEndOffset);
                ulong extentReadLength = extentReadEndOffset - extentReadStartOffset;

                ulong currentExtentReadOffset = extentReadStartOffset;
                ulong remainingExtentReadLength = extentReadLength;

                // Single loop iteration is the monotonic range of the index
                while (remainingExtentReadLength > 0)
                {
                    // TODO: I should probably lock the block & its load requests somehow to enforce consistency here
                    // Determine length of the monotonic range - bytes locally available
                    ulong currentReadIoBlockOffset = (currentExtentReadOffset / FragmentIndexBlockLoadContext.IoBlockLength) *FragmentIndexBlockLoadContext.IoBlockLength;
                    IoBlockIndexStatus currentReadIoBlockStatus = indexBlockContext.GetStatusForFileOffset(currentReadIoBlockOffset);
                    bool isIoBlockAvailable = ((currentReadIoBlockStatus & IoBlockIndexStatus.StreamedIn) == IoBlockIndexStatus.StreamedIn);









                }







            }












#error TODO

            // Lock the index lookup, check the index block load status, sync on pending load if any ~ use "EnsureIndexBlock"



            return new ReadResult() { Result = true, BytesRead = (uint)ReadIntern(buffer, offset, length, handle) };
        }*/

        /// <summary>
        /// Provides index block for given offset. If successfull the block yielded has a ref added.
        /// </summary>
        private FragmentIndexBlockLoadContext? GetIndexBlock(StandardContentServerRequestContext requestContext, SafeFileHandle indexHandle, ulong offset)
        {
            // TODO Use cache
            ControlContext<object>? ccontext = new();

            ulong indexBlockId = offset / FragmentIndexBlockLoadContext.FileLengthPerIndexBlock;

            bool attached = false, loading = false;
            FragmentIndexBlockLoadContext? indexBlockContext;

            lock (m_IndexLock)
            {
                if (m_IndexBlocks.TryGetValue(indexBlockId, out indexBlockContext) == false)
                {
                    indexBlockContext = new();
                    indexBlockContext.BlockIndex = indexBlockId;
                    indexBlockContext.IsLoaded = false;
                    indexBlockContext.IsLoadPending = false;
                    loading = true;

                    indexBlockContext.ControlContext = ccontext;

                    m_IndexBlocks[indexBlockId] = indexBlockContext;
                }
                else if (indexBlockContext.IsLoaded == false)
                {
                    indexBlockContext.ControlContext.RegisterForWait(ccontext);
                    attached = true;
                }
                else
                {
                    // TODO: "Add ref" to have means to keep this alive
                    indexBlockContext.AddRef();

                    return indexBlockContext;
                }
            }

            if (loading)
            {
                Span<byte> bytes = new Span<byte>(indexBlockContext.Bytes, 0, (int) FragmentIndexBlockLoadContext.IndexBlockLength);
                int indexBytesRead = RandomAccess.Read(indexHandle, bytes, (long) indexBlockId * FragmentIndexBlockLoadContext.IndexBlockLength);

                lock (m_IndexLock)
                {
                    // Note: Locking just this should be enough - to guarantee exclusion with incoming readers
                    indexBlockContext.ValidIndexBytes = (uint) indexBytesRead;
                    indexBlockContext.IsLoaded = true;
                }

                ccontext.Complete(indexBlockContext);

                // TODO: try/catch?
                indexBlockContext.AddRef();

                return indexBlockContext;
            }
            else
            {
                System.Diagnostics.Debug.Assert(attached);

                ccontext.Wait();

                var result = ccontext.FetchResult() as FragmentIndexBlockLoadContext;

                // TODO: try/catch?
                result.AddRef();

                return result;
            }
        }

        private static int ReadIntern(byte[] buffer, ulong offset, ulong length, SafeFileHandle? handle)
        {
            Span<byte> bytes = new Span<byte>(buffer, 0, (int)length);

            return RandomAccess.Read(handle, bytes, (long)offset);
        }

        private void HandleProgress(ulong offset)
        {
            ManualResetEvent? waitHandle;

            lock (HandleLock)
            {
                waitHandle = m_StreamingProgressEvent;
                m_FileBytesReceived = offset;
            }

            waitHandle?.Set();
            waitHandle?.Reset();
        }

        //private async Task<bool> StreamContentToLocalFile(Context0 requestContext)
        //{
        //    //return StreamContentToLocalFileViaApi(requestContext);
        //    return StreamContentToLocalFileViaService(requestContext);
        //}

        //FILE_FLAG_DELETE_ON_CLOSE

        // TODO: Use/maintain this in conjunction with native print API?
        // Of maybe more like "init this on first access/on boot"?
        private bool m_FileAvailableLocally = false;
        private bool m_DownloadNecessary = true;
        private bool m_IoError = false;

        // Note: this is specific to the "I'm streaming in everything" implementation.
        private ulong m_FileBytesReceived;

        public override bool EnsureFileHandleWithRef(StandardContentServerRequestContext requestContext)
        {
            return (GetFileHandleWithRef(requestContext) != null);
        }

        /// <summary>
        /// Creates file handle.
        /// </summary>
        /// <returns>File handle as created, or null if IO failed.</returns>
        /// <remarks>Only call this when you own a reference.</remarks>
        private FragmentedHandleGetResult? GetFileHandleWithRef(StandardContentServerRequestContext requestContext)
        {
            ControlContext<FragmentedHandleGetResult>? context = null;
            bool waiting = false;

            try
            {
                lock (HandleLock)
                {
                    if (m_ContentMode != ContentMode.None)
                    {
                        requestContext.FragmentedHandleGetResult.Mode = m_ContentMode;
                        requestContext.FragmentedHandleGetResult.ContentH = ((m_ContentMode == ContentMode.FullFile) ? m_FullFileHandle : m_FragmentFileHandle);
                        requestContext.FragmentedHandleGetResult.IndexH = m_IndexFileHandle;

                        return requestContext.FragmentedHandleGetResult;
                    }

                    context = requestContext.AcquireControlContext2();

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
                    (ContentMode mode, SafeFileHandle? contentHandle, SafeFileHandle? indexHandle, bool success) = CreateHandleInternal();

                    requestContext.FragmentedHandleGetResult.Mode = mode;
                    requestContext.FragmentedHandleGetResult.ContentH = contentHandle;
                    requestContext.FragmentedHandleGetResult.IndexH = indexHandle;

                    lock (HandleLock)
                    {
                        m_IoError = (success != true);

                        m_CreateHandleOp = null;
                    }

                    context.Complete(requestContext.FragmentedHandleGetResult);

                    return requestContext.FragmentedHandleGetResult;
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
        private FragmentedHandleGetResult? TryGetFileHandleWithRef(StandardContentServerRequestContext requestContext)
        {
            lock (HandleLock)
            {
                if (m_ContentMode != ContentMode.None)
                {
                    requestContext.FragmentedHandleGetResult.Mode = m_ContentMode;
                    requestContext.FragmentedHandleGetResult.ContentH = ((m_ContentMode == ContentMode.FullFile) ? m_FullFileHandle : m_FragmentFileHandle);
                    requestContext.FragmentedHandleGetResult.IndexH = m_IndexFileHandle;

                    return requestContext.FragmentedHandleGetResult;
                }
            }

            return null;
        }

        private string CanonicalizePath(string path)
        {
            string newPath = path.Replace('/', '\\');

            while (newPath.Contains(@"\\"))
            {
                newPath = newPath.Replace(@"\\", "\\");
            }

            return newPath;
        }

        private readonly object m_Lock = new object();
        private ContentMode m_ContentMode;
        private SafeFileHandle? m_FullFileHandle;
        private SafeFileHandle? m_IndexFileHandle;
        private SafeFileHandle? m_FragmentFileHandle;

        private (ContentMode mode, SafeFileHandle? contentHandle, SafeFileHandle? indexHandle, bool success) CreateHandleInternal()
        {
            m_Logger.LogTrace("CreateHandle: {path}", this.m_LocalPath);

            // Try open existing file
            {
                // TODO Use string builder from context?
                // TODO Force path with prefix already?
                string decoratedFullFilePath = @"\\?\" + m_LocalPath;

                IntPtr existingFileHandle = PInvoke.Windows.NativeMethods.CreateFile(decoratedFullFilePath, PInvoke.Windows.NativeMethods.EFileAccess.GenericRead | PInvoke.Windows.NativeMethods.EFileAccess.GenericWrite | PInvoke.Windows.NativeMethods.EFileAccess.Delete, PInvoke.Windows.NativeMethods.EFileShare.Read | EFileShare.Write | EFileShare.Delete, IntPtr.Zero, PInvoke.Windows.NativeMethods.ECreationDisposition.OpenExisting, PInvoke.Windows.NativeMethods.EFileAttributes.Normal, IntPtr.Zero);
                int fullFileOpenError = Marshal.GetLastWin32Error();
                SafeFileHandle existingHandleWrapper = new SafeFileHandle(existingFileHandle, true);

                if (existingHandleWrapper.IsInvalid == false)
                {
                    // Final file exists
                    // If there are other files (idx etc.) these are to be cleaned up asynchronously
                    lock (m_Lock)
                    {
                        m_FullFileHandle = existingHandleWrapper;
                        m_ContentMode = ContentMode.FullFile;
                    }

                    return (ContentMode.FullFile, existingHandleWrapper, null, true);
                }

                // TODO Enum/constant
                if (fullFileOpenError == 3)     // Path not found
                {
                    // TODO: Use native API, span instead
                    Directory.CreateDirectory(Path.GetDirectoryName(m_LocalPath));
                }
            }

            // Final file does not exist, check whether fragment file exists
            {
                string decoratedFragmentFilePath = @"\\?\" + m_LocalPath + ".frag";

                IntPtr fragmentFileHandle = PInvoke.Windows.NativeMethods.CreateFile(decoratedFragmentFilePath, PInvoke.Windows.NativeMethods.EFileAccess.GenericRead | PInvoke.Windows.NativeMethods.EFileAccess.GenericWrite | PInvoke.Windows.NativeMethods.EFileAccess.Delete, PInvoke.Windows.NativeMethods.EFileShare.Read | EFileShare.Write | EFileShare.Delete, IntPtr.Zero, PInvoke.Windows.NativeMethods.ECreationDisposition.OpenExisting, PInvoke.Windows.NativeMethods.EFileAttributes.Normal, IntPtr.Zero);
                int fragmentError = Marshal.GetLastWin32Error();
                SafeFileHandle fragmentHandleWrapper = new SafeFileHandle(fragmentFileHandle, true);

                if (fragmentHandleWrapper.IsInvalid == false)
                {
                    // Fragment file exists - check whether index file exists
                    string decoratedIndexFilePath = @"\\?\" + m_LocalPath + ".idx";

                    IntPtr indexFileHandle = PInvoke.Windows.NativeMethods.CreateFile(decoratedIndexFilePath, PInvoke.Windows.NativeMethods.EFileAccess.GenericRead | PInvoke.Windows.NativeMethods.EFileAccess.GenericWrite | PInvoke.Windows.NativeMethods.EFileAccess.Delete, PInvoke.Windows.NativeMethods.EFileShare.Read | EFileShare.Write | EFileShare.Delete, IntPtr.Zero, PInvoke.Windows.NativeMethods.ECreationDisposition.OpenExisting, PInvoke.Windows.NativeMethods.EFileAttributes.Normal, IntPtr.Zero);
                    int indexError = Marshal.GetLastWin32Error();
                    SafeFileHandle indexHandleWrapper = new SafeFileHandle(indexFileHandle, true);

                    if (indexHandleWrapper.IsInvalid == false)
                    {
                        // Index file exists - all good for fragmented case
                        // Index parts to be loaded on demand
                        lock (m_Lock)
                        {
                            m_FragmentFileHandle = fragmentHandleWrapper;
                            m_IndexFileHandle = indexHandleWrapper;
                            m_ContentMode = ContentMode.Fragments;
                        }

                        return (ContentMode.Fragments, fragmentHandleWrapper, indexHandleWrapper, true);
                    }

                    // Index file does not exist - consider the fragment file as invalid :]
                    fragmentHandleWrapper.Close();
                }
            }
                
            // m_Logger.LogTrace("CreateHandle: {path}: file does not exist, created new", this.m_LocalPath);

            // No valid file combination found -> go for new fragment scheme. Create new sparse fragment file and new regular index file.
            {
                string decoratedFragmentFilePath = @"\\?\" + m_LocalPath + ".frag";

                IntPtr fragmentFileHandle = PInvoke.Windows.NativeMethods.CreateFile(decoratedFragmentFilePath, PInvoke.Windows.NativeMethods.EFileAccess.GenericRead | PInvoke.Windows.NativeMethods.EFileAccess.GenericWrite | PInvoke.Windows.NativeMethods.EFileAccess.Delete, PInvoke.Windows.NativeMethods.EFileShare.Read | PInvoke.Windows.NativeMethods.EFileShare.Write | EFileShare.Delete, IntPtr.Zero, PInvoke.Windows.NativeMethods.ECreationDisposition.CreateAlways, PInvoke.Windows.NativeMethods.EFileAttributes.Normal, IntPtr.Zero);

                var fragmentHandleWrapper = new SafeFileHandle(fragmentFileHandle, true);
                int error = Marshal.GetLastWin32Error();

                if (fragmentHandleWrapper.IsInvalid)
                {
                    // Failed to create the file -> fatal
                    return (ContentMode.None, null, null, false);
                    
                    throw new InvalidOperationException();
                }

                // TODO: Only do this if the file is not short? Technically yes, at the same time I will be using full streaming for short files anyway.
                bool deviceIoResult = DeviceIoControl(fragmentFileHandle, (uint) EIOControlCode.FsctlSetSparse, 0, 0, 0, 0, out uint devideIoBytesReturned, 0);
                int deviceIoError = Marshal.GetLastWin32Error();

                if (deviceIoResult == false)
                {
                    // Failed to set the file as sparse -> fatal
                    return (ContentMode.None, null, null, false);

                    throw new InvalidOperationException();
                }

                // Create the index file
                string decoratedIndexFilePath = @"\\?\" + m_LocalPath + ".idx";

                IntPtr indexFileHandle = PInvoke.Windows.NativeMethods.CreateFile(decoratedIndexFilePath, PInvoke.Windows.NativeMethods.EFileAccess.GenericRead | PInvoke.Windows.NativeMethods.EFileAccess.GenericWrite | PInvoke.Windows.NativeMethods.EFileAccess.Delete, PInvoke.Windows.NativeMethods.EFileShare.Read | PInvoke.Windows.NativeMethods.EFileShare.Write | EFileShare.Delete, IntPtr.Zero, PInvoke.Windows.NativeMethods.ECreationDisposition.CreateAlways, PInvoke.Windows.NativeMethods.EFileAttributes.Normal, IntPtr.Zero);

                var indexHandleWrapper = new SafeFileHandle(indexFileHandle, true);
                int indexError = Marshal.GetLastWin32Error();

                if (indexHandleWrapper.IsInvalid)
                {
                    // Failed to create the index file -> fatal
                    fragmentHandleWrapper.Dispose();

                    return (ContentMode.None, null, null, false);

                    throw new InvalidOperationException();
                }

                // I have both sparse fragment file and index file created, let's go
                lock (m_Lock)
                {
                    m_FragmentFileHandle = fragmentHandleWrapper;
                    m_IndexFileHandle = indexHandleWrapper;
                    m_ContentMode = ContentMode.Fragments;
                }

                return (ContentMode.Fragments, fragmentHandleWrapper, indexHandleWrapper, true);
            }
        }

        public override ulong GetFileLength()
        {
            throw new NotSupportedException("Fragmentable file access context does not guarantee file length knowledge");
        }

        private ControlContext<FragmentedHandleGetResult>? m_CreateHandleOp;

        // TODO: I can't use this just like that as caller would be forced to stream the file in whole before proceeding, which is undesirable. I need 'streamer' service to own these operations, and only have callers wait for the outcome.
        //private ControlContext<object>? m_StreamFileOp;

        private Task<bool>? m_StreamFileTask;
        private ManualResetEvent? m_StreamingProgressEvent;

        private object HandleLock => this;

        private SafeFileHandle? m_FileHandle;

        // TODO: Disposal needs to be ref-safe!!
        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    m_FragmentFileHandle?.Dispose();
                    m_FragmentFileHandle = null;

                    m_IndexFileHandle?.Dispose();
                    m_IndexFileHandle = null;

                    m_FullFileHandle?.Dispose();
                    m_FullFileHandle = null;
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        ~FragmentableFileAccessContext()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: false);
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        #region Service streaming!

        public void NotifyWrittenOffset(ulong offset)
        {
            ManualResetEvent? waitHandle;

            lock (HandleLock)
            {
                waitHandle = m_StreamingProgressEvent;
                m_FileBytesReceived = offset;
            }

            waitHandle?.Set();
            waitHandle?.Reset();
        }

        private void HandleExtentWrite2(byte[] content, int bytesToWrite, SafeFileHandle handle, FragmentIndexBlockLoadContext indexBlock, ulong oggset)
        {
            // m_Logger.LogInformation("HandleExtentWrite2: {path}: {offset}+{Length}", this.m_LocalPath, oggset, bytesToWrite);

            //var handle = GetFileHandleWithRef(null!);
            var span = new ReadOnlySpan<byte>(content, 0, bytesToWrite);

            RandomAccess.Write(handle!, span, (long) oggset);

            //#error TODO: I need to compute index information and update the index block - I should/shall keep it locked here as a member, too

            ulong currentOffset = Align(oggset, FragmentIndexBlockLoadContext.IndexBlockLength);

            System.Diagnostics.Debug.Assert(currentOffset == oggset);

            lock (m_IndexLock)
            {
                while (currentOffset < oggset + (ulong) bytesToWrite)
                {
                    indexBlock.SetStatusForFileOffset(this, currentOffset, true, false);

                    currentOffset += FragmentIndexBlockLoadContext.IndexBlockLength;
                }
            }
        }

        /*
        private bool StreamContentToLocalFileViaService(Context0 requestContext)
        {
            m_Logger.LogDebug("StreamContentToLocalFileViaService: {path}", this.m_LocalPath);

            try
            {
                AddRef();

                // Ensure handle is ready
                var handle = GetFileHandleWithRef(requestContext);

                var context = m_Owner.StreamingService.StreamContent(this, new StreamingRequestExtent() { Offset = 0, Length = ulong.MaxValue });

                context.WaitForCompletion();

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

                    //m_FileLength123 = (ulong) length;
                }

                waitHandle?.Set();

                string fileName = Path.GetFileName(m_LocalPath);
                string fullPath = @"\\?\" + CanonicalizePath(m_LocalPath);

#warning TODO: Need to allocate the path buffer dynamically!!!
                NativeMethods2.FileInformation info = new();

                info.FILE_RENAME_INFO.ReplaceIfExists = false;
                info.FILE_RENAME_INFO.RootDirectory = IntPtr.Zero;
                info.FILE_RENAME_INFO.FileNameLength = (uint)(fullPath.Length * 2);
                info.FILE_RENAME_INFO.FileName = fullPath;

                bool xres = NativeMethods2.SetFileInformationByHandle(handle, NativeMethods2.FileInformationClass.FileRenameInfo, ref info, Marshal.SizeOf(info));
                int lastError = Marshal.GetLastWin32Error();

                Debug.Assert(xres);

                m_Logger.LogDebug("StreamContentToLocalFileViaService: {path}, delete flag unset", this.m_LocalPath);

                return true;
            }
            finally
            {
                ReleaseRef();
            }
        }*/
        #endregion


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
            FragmentedHandleGetResult? handle = TryGetFileHandleWithRef(requestContext);

            if (handle == null)
            {
                return;
            }

            if (handle.Mode == ContentMode.FullFile)
            {
                // Means the file has been streamed in completely *before*
                return;
            }

            // Flush file handle (writes) if necessary
            // TODO: Detect _necessary_ -- based on version?
            if (handle.ContentH != null)
            {
                NativeMethods.FlushFileBuffers(handle.ContentH.DangerousGetHandle());
            }

            // Flush index blocks if necessary
            // TODO: Detect _necessary_ -- based on version?
            List<(ulong Id, FragmentIndexBlockLoadContext Context, MaintenanceAction Action, UsageToken Token)> contextsToProcess = new();

            lock (m_IndexLock)
            {
                foreach (var contextPair in m_IndexBlocks)
                {
                    var maintenanceMode = contextPair.Value.CheckForMaintenance(terminal);

                    if (maintenanceMode != MaintenanceAction.None)
                    {
                        contextsToProcess.Add((contextPair.Key, contextPair.Value, maintenanceMode, contextPair.Value.GetToken()));
                    }
                }
            }

            foreach (var context in contextsToProcess)
            {
                if ((context.Action & MaintenanceAction.Flush) == MaintenanceAction.Flush)
                {
                    context.Context.Flush(requestContext, handle.IndexH!);
                }
            }

            lock (m_IndexLock)
            {
                foreach (var context in contextsToProcess)
                {
                    if (((context.Action & MaintenanceAction.Remove) == MaintenanceAction.Remove))
                    {
                        System.Diagnostics.Debug.Assert(context.Token.Refs == 0);

                        UsageToken currentToken = context.Context.GetToken();

                        if (context.Token.Equals(currentToken))
                        {
                            // TODO: I definitely need to cache these and their memory!
                            m_IndexBlocks.Remove(context.Id);
                        }
                        else
                        {
                            System.Diagnostics.Debug.Assert(terminal == false);
                        }
                    }
                }
            }
        }
    }
}
