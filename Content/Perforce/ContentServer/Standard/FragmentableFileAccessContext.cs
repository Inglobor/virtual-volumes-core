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
using WW.VV.Content.Perforce.ContentServer.PInvoke.Linux;
using static WW.VV.Content.Perforce.ContentServer.PInvoke.Linux.NativeMethodsLx;
using System.Security;

namespace WW.VV.Content.Perforce.ContentServer.Standard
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

        public FragmentableFileAccessContext(Server server, string localPath, DepotObjectHandle typedHandle, ILogger logger, ulong fileSizeEstimate)
        {
            m_Logger = logger;

            // TODO: Require canonicalized already!
            m_LocalPath = Platform_CanonicalizePath(localPath);
            m_Owner = server;

            m_TypedHandle = typedHandle;
            m_EstimatedSize = fileSizeEstimate;
        }

        // TODO: Abstract refs to base
        private volatile int m_RefCount;

        public void ReleaseRef()
        {
            ExtendExpiration();
            Interlocked.Decrement(ref m_RefCount);
        }

        private ulong m_EstimatedSize = ulong.MaxValue;

        protected override ulong GetInstantFileSizeEstimate()
        {
            return m_EstimatedSize;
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
                m_Logger.LogError("Fragmented content: {Name}, file handle invalid", m_LocalPath);

                // Failed to acquire the handle.
                return new ReadResult() { Result = false };
            }

            if (handle.Mode == ContentMode.FullFile)
            {
                // Full file has been streamed in already, just read the extent
                uint bytesRead = (uint)ReadIntern(buffer, offset, length, handle.ContentH);

                if (minimalExpectedLength.HasValue && (bytesRead < minimalExpectedLength.Value))
                {
                    m_Logger.LogError("Fragmented content: {Name}, ReadIntern for offset {Offset} completed with less IO than expected ({Actual} vs. {Expected})", m_LocalPath, offset, bytesRead, minimalExpectedLength.Value);
                }

                OnContentBytesRead(bytesRead);

                return new ReadResult() { Result = true, BytesRead = bytesRead };
            }
            else if (handle.Mode == ContentMode.None)
            {
                m_Logger.LogError("Fragmented content: {Name}, content mode _none_", m_LocalPath);

                return new ReadResult() { Result = false };
            }
            else
            {
                // Fragmented mode -- query index to see whether the content is in
                var result = ReadContentInFragmentedMode(requestContext, buffer, offset, length, handle, minimalExpectedLength);

                if (minimalExpectedLength.HasValue && (result.BytesRead < minimalExpectedLength.Value))
                {
                    m_Logger.LogError("Fragmented content: {Name}, ReadContentInFragmentedMode for offset {Offset} completed with less IO than expected ({Actual} vs. {Expected}) - {Result}", m_LocalPath, offset, result.BytesRead, minimalExpectedLength.Value, result.Result);

                    result = ReadContentInFragmentedMode(requestContext, buffer, offset, length, handle, minimalExpectedLength, dbgVerbose: true);

                    m_Logger.LogError("Fragmented content: {Name}, ReadContentInFragmentedMode for offset {Offset} completed with less IO than expected ({Actual} vs. {Expected}) - {Result} (retry)", m_LocalPath, offset, result.BytesRead, minimalExpectedLength.Value, result.Result);
                }

                OnContentBytesRead(result.BytesRead);

                return result;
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
                owner.m_Logger.LogTrace("SetStatusForFileOffset: {path}: {offset}, {nonZero}, {eof}", owner.m_LocalPath, offset, nonZero, eof);

                ulong localOffset = offset - BlockIndex * FileLengthPerIndexBlock;
                uint logicalSlot = (uint)(localOffset / IoBlockLength);
                uint byteIdx = logicalSlot / 4, byteOff = logicalSlot & 3;

                byte mask = (byte) (eof ? IoBlockIndexStatus.EOF : (nonZero ? (IoBlockIndexStatus.NonZero | IoBlockIndexStatus.StreamedIn) : IoBlockIndexStatus.StreamedIn));
                byte maskVal = (byte) (mask << (byte)(byteOff + byteOff));

                Bytes[byteIdx] |= maskVal;

                OnWrite();
            }
            internal void ResetStatusForFileOffset(FragmentableFileAccessContext owner, ulong offset0)
            {
                owner.m_Logger.LogTrace("ResetStatusForFileOffset: {path}: {offset}", owner.m_LocalPath, offset0);

                for (uint index = 0; index < 16; ++index) // TODO: Better?
                {
                    ulong offset = offset0 + index * IoBlockLength;

                    ulong localOffset = offset - BlockIndex * FileLengthPerIndexBlock;
                    uint logicalSlot = (uint)(localOffset / IoBlockLength);
                    uint byteIdx = logicalSlot / 4, byteOff = logicalSlot & 3;

                    byte mask = (byte)IoBlockIndexStatus.None;
                    byte maskVal = (byte)(mask << (byte)(byteOff + byteOff));

                    Bytes[byteIdx] = maskVal;

                    OnWrite();
                }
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
            private readonly ulong m_Offset;
            private readonly ulong m_Length;
            private SafeFileHandle m_TargetH;
            private SafeFileHandle m_TargetIdxH;
            private FragmentIndexBlockLoadContext m_OriginalIndexBlockCtx;

            public ulong Offset => m_Offset;
            public ulong Length => m_Length;

            private bool m_DbgVerbose;

            public bool Verbose => m_DbgVerbose;

            public bool FullFile { get; private set; }

            public FragmentStreamingContext(FragmentableFileAccessContext owner, ulong offset, ulong length, SafeFileHandle contentHandle, SafeFileHandle indexHandle, FragmentIndexBlockLoadContext indexBlockContext, bool fullFile, bool dbgVerbose = false)
            {
                this.m_Owner = owner;
                this.m_Offset = offset;
                this.m_Length = length;

                m_TargetH = contentHandle;
                m_TargetIdxH = indexHandle;
                m_OriginalIndexBlockCtx = indexBlockContext;

                m_DbgVerbose = dbgVerbose;
                FullFile = fullFile;

                // TODO: Can't do this here as currently the construction != usage!
                //m_IdxH.AddRef();
            }

            public ControlContext<object>? ControlContext { get; set; } = null;

            public DepotObjectHandle TypedHandle => m_Owner.TypedHandle;

            public void NotifyIoComplete(ulong totalBytesWritten, bool ioResult)
            {
                if (m_DbgVerbose)
                {
                    m_Owner.m_Logger.LogWarning("NotifyIoComplete: {Bytes}, {Result}", totalBytesWritten, ioResult);
                }

                if (FullFile)
                {
                    m_Owner.OnStreamingFullFileIoComplete(this, this.m_TargetIdxH, totalBytesWritten, ioResult);
                }
                else
                {
                    m_Owner.OnStreamingSegmentIoComplete(this, m_OriginalIndexBlockCtx, m_Offset, totalBytesWritten, ioResult);
                }

                // TODO: Proper/better lifetime management for _this_ - "dispose" or alike
                m_OriginalIndexBlockCtx.ReleaseRef();
                m_OriginalIndexBlockCtx = null;
            }

            public void NotifyWrittenOffset(ulong notifyWriteOffset)
            {
                // TODO: When, how?
                // throw new NotImplementedException();
            }

            public void HandleExtentWrite(StreamingRequestExtent value, byte[] bytes, int bytesWritten)
            {
                if (m_DbgVerbose)
                {
                    m_Owner.m_Logger.LogInformation("HandleExtentWrite: {path}: {offset}+{length} ({bytesWritten})", m_Owner.m_LocalPath, m_Offset + value.Offset, value.Length, bytesWritten);
                }

                //#error TODO: This is wrong, it is possible the IO is concurrent and `m_Offset` therefore cannot be used this way. I need to use the extent instead!!
                m_Owner.m_Logger.LogTrace("HandleExtentWrite: {path}: {offset}+{length} ({bytesWritten})", m_Owner.m_LocalPath, m_Offset + value.Offset, value.Length, bytesWritten);

                ulong currentOffset = m_Offset + value.Offset;
                ulong currentBlockIndex = GetIndexBlockId(currentOffset);

                FragmentIndexBlockLoadContext indexBlockContext = m_OriginalIndexBlockCtx;
                bool releaseRef = false;

                try
                {
                    if (indexBlockContext.BlockIndex != currentBlockIndex)
                    {
                        // Need to fetch this from the authorities
                        StandardContentServerRequestContext requestContext = new();
                        FragmentIndexBlockLoadContext? loadedBlock = m_Owner.GetIndexBlock(requestContext, m_TargetIdxH, currentOffset);

                        if (loadedBlock == null)
                        {
                            m_Owner.m_Logger.LogError("Fragmented content: HandleExtentWrite failed to fetch index block for offset '{Offset}'", currentOffset);

                            return;
                        }

                        indexBlockContext = loadedBlock;
                        releaseRef = true;
                    }

                    m_Owner.HandleExtentWrite2(bytes, bytesWritten, m_TargetH, indexBlockContext, m_Offset + value.Offset, m_DbgVerbose);
                }
                finally
                {
                    if (releaseRef)
                    {
                        indexBlockContext.ReleaseRef();
                    }
                }
            }

            public bool PerformIo(IWriteCallback writeCallback, ulong? offset, ulong? length)
            {
                bool res = m_Owner.m_Owner.Api.PrintDepotFileToCallback(TypedHandle.ConnectionConfiguration, TypedHandle.DepotPath, TypedHandle.Revision, writeCallback, offset, length, verbose: m_DbgVerbose);

                if (m_DbgVerbose)
                {
                    m_Owner.m_Logger.LogWarning("PerformIo: {Path}: {Offset}+{Length} ({Res})", m_Owner.m_LocalPath, offset, length, res);
                }

                return res;
            }
        }

        private void OnStreamingFullFileIoComplete(FragmentStreamingContext context, SafeFileHandle indexH, ulong totalBytesWritten, bool ioResult)
        {
            m_Logger.LogTrace("OnStreamingFullFileIoComplete: {path}: {offset}, {bytesWritten}; {ioResult}", m_LocalPath, 0, totalBytesWritten, ioResult);

            // Offset of next index block
            ulong currentOffset = 0;

            while (currentOffset < totalBytesWritten)
            {
                // FragmentedHandleGetResult handle,
                FragmentIndexBlockLoadContext? indexBlockContext = GetIndexBlock(null, indexH, currentOffset);

                if (indexBlockContext == null)
                {
                    // IO error
                    // if (dbgVerbose)
                    {
                        m_Logger.LogWarning("\t{Name}: index block context is invalid", m_LocalPath);
                    }

                    // TODO?
                    m_IoError = true;

                    return;
                }

                try
                {
                    lock (m_IndexLock)
                    {
                        if (ioResult)
                        {
                            ulong endOffset = Math.Min(totalBytesWritten, currentOffset + FragmentIndexBlockLoadContext.FileLengthPerIndexBlock);

                            while (currentOffset < endOffset)
                            {
                                indexBlockContext.SetStatusForFileOffset(this, currentOffset, true, true);
                                currentOffset += FragmentIndexBlockLoadContext.IndexBlockLength;
                            }
                        }
                        else
                        {
                            // TODO? Else mark as failed or such?
                        }
                    }
                }
                finally
                {
                    indexBlockContext.ReleaseRef();
                }
            }

            lock (m_IndexLock)
            {
                m_StreamingRequests.Remove(currentOffset);
            }
        }

        private void OnStreamingSegmentIoComplete(FragmentStreamingContext request, FragmentIndexBlockLoadContext indexBlock, ulong offset, ulong bytesWritten, bool ioResult)
        {
            m_Logger.LogTrace("OnStreamingSegmentIoComplete: {path}: {offset}, {bytesWritten}; {ioResult}", m_LocalPath, offset, bytesWritten, ioResult);

            lock (m_IndexLock)
            {
                if (ioResult)
                {
                    ulong currentOffset = ((offset + bytesWritten + FragmentIndexBlockLoadContext.IoBlockLength - 1) / FragmentIndexBlockLoadContext.IoBlockLength) * FragmentIndexBlockLoadContext.IoBlockLength;
// #error TODO: This is the place responsible for writing invalid bits - seems like it "ends" existing streamings?
                    // TODO: Use member from `request` for the end offset here!
                    // TODO: Yes -- ^^ indicates I ignore "actual bytes received vs. expected" and just go for whatever arrives regardless the validity!!!

                    while (currentOffset < offset + request.Length)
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

            /// <summary>
            /// EOF semantics is only valid if this is the sole flag set.
            /// </summary>
            EOF = NonZero
        }

        struct IoBlockIndexStatus2
        {
            public IoBlockIndexStatus Flags { get; init; }

            public bool EOF => (Flags == IoBlockIndexStatus.EOF);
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

        internal const uint MinimalIoStreamingBlockSize = 64 * 1024;

        /// <summary>
        /// Size of streaming unit.
        /// </summary>
        internal const uint IoStreamingBlockSize = MinimalIoStreamingBlockSize;

        private ReadResult ReadContentInFragmentedMode(StandardContentServerRequestContext requestContext, byte[] buffer, ulong offset, ulong length, FragmentedHandleGetResult handle, uint? minimalExpectedLength, bool dbgVerbose = false)
        {
            if (handle.IndexH == null)
            {
                if (dbgVerbose)
                {
                    m_Logger.LogWarning("\t{Name}: index handle invalid", m_LocalPath);
                }

                return new ReadResult() { Result = false };
            }

            // Physical read start and end
            ulong overallReadStartOffset = offset;
            ulong overallReadEndOffset = offset + length;
            ulong overallReadLength = length;

            ulong overallReadOffset = offset;
            ulong overallRemainingReadLength = length;
            ulong overallBytesRead = 0;

            bool failsafeFullSyncAttempted = false, streamFullFile = false;

            // Single loop iteration is the IO on range of single index block
            while (overallRemainingReadLength > 0)
            {
                System.Diagnostics.Debug.Assert(overallReadOffset + overallRemainingReadLength == overallReadEndOffset);
                System.Diagnostics.Debug.Assert(overallReadStartOffset + overallBytesRead == overallReadOffset);

                if (dbgVerbose)
                {
                    m_Logger.LogWarning("\t{Name}: index block IO range for {Offset}", m_LocalPath, overallReadOffset);
                }

                // Get index block for current read offset (may include wait)
                FragmentIndexBlockLoadContext? indexBlockContext = GetIndexBlock(requestContext, handle.IndexH, overallReadOffset);

                if (indexBlockContext == null)
                {
                    // IO error
                    if (dbgVerbose)
                    {
                        m_Logger.LogWarning("\t{Name}: index block context is invalid", m_LocalPath);
                    }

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

                    int currentBlockIteration = 0;

                    // Single loop iteration is the range of overlap of index block and current (single) streaming block
                    while (extentRemainingReadLength > 0)
                    {
                        System.Diagnostics.Debug.Assert(extentReadOffset + extentRemainingReadLength == extentReadEndOffset);
                        System.Diagnostics.Debug.Assert(extentReadStartOffset + extentBytesRead == extentReadOffset);

                        // Determine the extent of access block -- the logical one (64k)
                        ulong alignedBlockReadStartOffset = Align(extentReadOffset, IoStreamingBlockSize);
                        ulong alignedBlockReadEndOffset = alignedBlockReadStartOffset + IoStreamingBlockSize;

                        ulong alignedBlockReadLength = Math.Min(alignedBlockReadEndOffset, extentReadEndOffset) - extentReadOffset;

                        if (dbgVerbose)
                        {
                            m_Logger.LogWarning("\t{Name}: streaming block IO range for {Offset} ({S}, {E}, {L})", m_LocalPath, extentReadOffset, alignedBlockReadStartOffset, alignedBlockReadEndOffset, alignedBlockReadLength);
                        }

                        // Now lock the index and verify the index block contains records for all items
                        bool available;
                        IoBlockIndexStatus2[]? statuses;
                        FragmentStreamingContext? currentFragmentStreamingCtx = null;

                        var (exStart, exLength) = FragmentOffsetHelper.GetStreamingBlockExtent(streamFullFile, alignedBlockReadStartOffset);

                        FragmentStreamingContext newFragmentStreamingCtx = new(this, exStart, exLength, handle.ContentH!, handle.IndexH, indexBlockContext, streamFullFile, dbgVerbose: dbgVerbose || streamFullFile);
                        bool streamingTheBlock = false, waitingForStreaming = false;
                        ControlContext<object> streamingCC = new();
                        ulong alignedAvailableLength;

                        lock (m_IndexLock)
                        {
                            (available, statuses, alignedAvailableLength) = indexBlockContext.GetStatusForRange(alignedBlockReadStartOffset, IoStreamingBlockSize);

                            if (dbgVerbose)
                            {
                                m_Logger.LogWarning("\t{Name}: got status for {Offset}: available: {A}, length avl: {L}", m_LocalPath, alignedBlockReadStartOffset, available, alignedAvailableLength);

                                if (statuses != null)
                                {
                                    m_Logger.LogWarning("\t\tStatuses: {Dbg}", String.Join("; ", statuses.Select(s => $"{s.Flags}")));
                                }
                            }

                            if (available == false || streamFullFile)
                            {
                                if (dbgVerbose)
                                {
                                    m_Logger.LogWarning("\t{Name}: Not available, streaming", m_LocalPath);
                                }

                                if (m_StreamingRequests.TryGetValue(newFragmentStreamingCtx.Offset, out currentFragmentStreamingCtx) && ((currentFragmentStreamingCtx.FullFile == streamFullFile) || (streamFullFile == false)))
                                {
                                    if (dbgVerbose)
                                    {
                                        m_Logger.LogWarning("\t{Name}: Not available, waiting for streaming request", m_LocalPath);
                                    }

                                    waitingForStreaming = true;
                                    currentFragmentStreamingCtx.ControlContext.RegisterForWait(streamingCC);
                                }
                                else
                                {
                                    if (dbgVerbose)
                                    {
                                        m_Logger.LogWarning("\t{Name}: Not available, issuing streaming request", m_LocalPath);
                                    }

                                    streamingTheBlock = true;
                                    m_StreamingRequests[newFragmentStreamingCtx.Offset] = newFragmentStreamingCtx;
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
                                if (streamFullFile)
                                {
                                    streamFullFile = false;

                                    m_Logger.LogWarning("Attempting to stream file '{Path}' in full due to previous streaming errors (offset is {Offset}).", this.m_LocalPath, newFragmentStreamingCtx.Offset);

                                    var context = m_Owner.StreamingService.StreamContent(newFragmentStreamingCtx, new StreamingRequestExtent() { Offset = 0, Length = ulong.MaxValue });

                                    context.WaitForCompletion();
                                }
                                else
                                {
                                    var context = m_Owner.StreamingService.StreamContent(newFragmentStreamingCtx, new StreamingRequestExtent() { Offset = newFragmentStreamingCtx.Offset, Length = newFragmentStreamingCtx.Length });

                                    context.WaitForCompletion();
                                }

                                streamingCC.Complete();
                            }
                            else
                            {
                                System.Diagnostics.Debug.Assert(waitingForStreaming);

                                streamingCC.Wait();
                            }

                            if (dbgVerbose)
                            {
                                m_Logger.LogWarning("\t{Name}: Was not available, streaming request completed", m_LocalPath);
                            }

                            // TODO: I may have a streaming error pending here now (!)
                            // Ensure the index is now loaded
                            lock (m_IndexLock)
                            {
                                (available, statuses, alignedAvailableLength) = indexBlockContext.GetStatusForRange(alignedBlockReadStartOffset, IoStreamingBlockSize);

                                if (dbgVerbose)
                                {
                                    m_Logger.LogWarning("\t{Name}: re-got status for {Offset}: available: {A}, length avl: {L}", m_LocalPath, alignedBlockReadStartOffset, available, alignedAvailableLength);

                                    if (statuses != null)
                                    {
                                        m_Logger.LogWarning("\t\tStatuses: {Dbg}", String.Join("; ", statuses.Select(s => $"{s.Flags}")));
                                    }
                                }

                                if (available == false)
                                {
                                    // Streaming failed!
                                    return new ReadResult() { Result = false, BytesRead = (uint)overallBytesRead };
                                }
                            }
                        }

#warning TODO block status interpretation
                        // TODO: `streamingAlignedReadStartOffset` is the start offset of the status query block
                        // I should go through each status block (of length `IoBlockLength`) and check whether it has overlap with my read target. If all overlaps have "all zero" then I don't need to do the read. If some has "non-zero" I should perform the read and then re-run the loop and check corresponding block is non-zero. If the check fails I should abort this content and re-stream.

                        // Here I'm making an assumption that `length` is accurate and respects _real_ length of the content.
                        // This is important for decisions as to whether source content is valid or not
                        if (statuses == null)
                        {
                            // TODO Log fatal internal failure
                            m_Logger.LogError("Fragmented content: {Name}, ReadContentInFragmentedMode for offset {Offset}: statuses are invalid", m_LocalPath, offset);

                            return new ReadResult() { Result = true, BytesRead = (uint)overallBytesRead };
                        }

                        // Index of current status block
                        uint statusIndex = 0;
                        // If set, all status blocks of interest are zero in content -> streaming block read can be skipped
                        bool allStatusBlocksZero = true;
                        bool anyStatusBlocksFailures = false;
                        // Offset of current content block within current streaming block (for which I have statuses at hand)
                        int inBlockOffset = 0;

                        while (statusIndex < IoStreamingBlockSize / FragmentIndexBlockLoadContext.IndexBlockLength)
                        {
                            ulong cellStartOffset = alignedBlockReadStartOffset + statusIndex * FragmentIndexBlockLoadContext.IndexBlockLength;
                            ulong cellEndOffset = alignedBlockReadStartOffset + (statusIndex + 1) * FragmentIndexBlockLoadContext.IndexBlockLength;

                            if (dbgVerbose)
                            {
                                m_Logger.LogWarning("\t{Name}: Status loop for {Index} ({S}, {E})", m_LocalPath, statusIndex, cellStartOffset, cellEndOffset);
                            }

                            if (cellEndOffset <= extentReadOffset)
                            {
                                if (dbgVerbose)
                                {
                                    m_Logger.LogWarning("\t{Name}: Status loop: not interesting for offset {Offset} (too early)", m_LocalPath, extentReadOffset);
                                }

                                // Not reading this one, don't give a shit
                                statusIndex++;

                                continue;
                            }

                            if (cellStartOffset >= extentReadEndOffset)
                            {
                                if (dbgVerbose)
                                {
                                    m_Logger.LogWarning("\t{Name}: Status loop: not interesting for offset {Offset} (too late), breaking loop", m_LocalPath, extentReadEndOffset);
                                }

                                // Not reading this nor any subsequent cell
                                break;
                            }

                            var statusBlock = statuses[statusIndex];

                            // This is a cell I care about and I _should_ be reading it

                            // Check if the block is valid
                            if (statusBlock.EOF || statusBlock.StreamedIn == false)
                            {
                                if (dbgVerbose)
                                {
                                    m_Logger.LogWarning("\t{Name}: Status loop: setting block failure ({Flags})", m_LocalPath, statusBlock.Flags);
                                }

                                anyStatusBlocksFailures = true;

                                break;
                            }

                            if (statusBlock.NonZero)
                            {
                                if (dbgVerbose)
                                {
                                    m_Logger.LogWarning("\t{Name}: Status loop: non-zero", m_LocalPath);
                                }

                                allStatusBlocksZero = false;
                            }

                            statusIndex++;
                        }

                        if (anyStatusBlocksFailures /* Something bad happened */)
                        {
                            m_Logger.LogTrace("Resetting streaming block status for {Path} as offset {Offset}", this.m_LocalPath, alignedBlockReadStartOffset);

                            if (dbgVerbose)
                            {
                                m_Logger.LogInformation("\tResetting streaming block status for {Path} as offset {Offset}", this.m_LocalPath, alignedBlockReadStartOffset);
                            }

                            const int MaxRetries = 3;

                            if ((currentBlockIteration == MaxRetries) && (failsafeFullSyncAttempted == false))
                            {
                                failsafeFullSyncAttempted = true;
                                streamFullFile = true;
                            }

                            indexBlockContext.ResetStatusForFileOffset(this, alignedBlockReadStartOffset);

                            if (currentBlockIteration > MaxRetries)
                            {
                                if (dbgVerbose)
                                {
                                    m_Logger.LogInformation("\t{Name}: Breaking up the reset loop after retries", this.m_LocalPath);
                                }

                                return new ReadResult() { Result = true, BytesRead = (uint)overallBytesRead };
                            }

                            currentBlockIteration++;

                            continue;
                        }
                        else
                        {
                            if (dbgVerbose)
                            {
                                m_Logger.LogTrace("\tStreaming block for {Path} at offset {Offset} seems healthy", this.m_LocalPath, alignedBlockReadStartOffset);
                            }
                        }

                        // Now it's granted all IO actually "completed" (or so) -> proceed with the read!
                        Span<byte> bytes = new Span<byte>(buffer, (int)overallBytesRead, (int)alignedBlockReadLength);
                        int br = RandomAccess.Read(handle.ContentH, bytes, (long)extentReadOffset);

                        if (dbgVerbose)
                        {
                            m_Logger.LogWarning("\t{Path}: read {Bytes} from {Offset}, got {B2} bytes", this.m_LocalPath, alignedBlockReadLength, extentReadOffset, br);
                        }

                        if (br == 0 && br != (int)alignedBlockReadLength)
                        {
                            m_Logger.LogWarning("{Path}: bytes read not match expected read span. Offset {Offset}, expected {Length}, got {ReadLength}", m_LocalPath, overallBytesRead, alignedBlockReadLength, br);
                        }

                        // TODO: Now I should do the re-check on status blocks and complain about unexpected zero blocks
                        // I need to start checking for all-zero block status first

                        extentRemainingReadLength -= alignedBlockReadLength;
                        extentReadOffset += alignedBlockReadLength;
                        extentBytesRead += (uint)br;

                        currentBlockIteration = 0;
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

            if (dbgVerbose)
            {
                m_Logger.LogWarning("\t{Path}: complete, read {Bytes}", this.m_LocalPath, overallBytesRead);
            }

            // TODO: support "EnsureIndexBlock" for "async" load

            return new ReadResult() { Result = true, BytesRead = (uint)overallBytesRead };
        }

        /// <summary>
        /// Provides index block for given offset. If successfull the block yielded has a ref added.
        /// </summary>
        private FragmentIndexBlockLoadContext? GetIndexBlock(StandardContentServerRequestContext requestContext, SafeFileHandle indexHandle, ulong offset)
        {
            // TODO Use cache
#warning TODO: Close the index handle when it's clear block(s) loaded cover the full file
            ControlContext<object>? ccontext = new();

            ulong indexBlockId = GetIndexBlockId(offset);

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
                Span<byte> bytes = new Span<byte>(indexBlockContext.Bytes, 0, (int)FragmentIndexBlockLoadContext.IndexBlockLength);
                int indexBytesRead = RandomAccess.Read(indexHandle, bytes, (long)indexBlockId * FragmentIndexBlockLoadContext.IndexBlockLength);

                lock (m_IndexLock)
                {
                    // Note: Locking just this should be enough - to guarantee exclusion with incoming readers
                    indexBlockContext.ValidIndexBytes = (uint)indexBytesRead;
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

        internal static ulong GetIndexBlockId(ulong offset)
        {
            return offset / FragmentIndexBlockLoadContext.FileLengthPerIndexBlock;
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

        public static string Platform_CanonicalizePath(string path)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                string newPath = path.Replace('/', '\\');

                while (newPath.Contains(@"\\"))
                {
                    newPath = newPath.Replace(@"\\", "\\");
                }

                return newPath;
            }
            else
            {
                string newPath = path.Replace('\\', '/');

                while (newPath.Contains(@"//"))
                {
                    newPath = newPath.Replace(@"//", "/");
                }

                return newPath;
            }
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
                (int fullFileOpenError, SafeFileHandle existingHandleWrapper) = Platform_OpenFile(m_LocalPath);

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
                (int _, SafeFileHandle fragmentHandleWrapper) = Platform_OpenFile(m_LocalPath + ".frag");

                if (fragmentHandleWrapper.IsInvalid == false)
                {
                    // Fragment file exists - check whether index file exists
                    (int _, SafeFileHandle indexHandleWrapper) = Platform_OpenFile(m_LocalPath + ".idx");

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
                (int _, SafeFileHandle fragmentHandleWrapper) = Platform_CreateFile(m_LocalPath + ".frag", sparse: true);

                if (fragmentHandleWrapper.IsInvalid)
                {
                    // Failed to create the file -> fatal
                    return (ContentMode.None, null, null, false);
                }

                // Create the index file
                (int _, SafeFileHandle indexHandleWrapper) = Platform_CreateFile(m_LocalPath + ".idx");

                if (indexHandleWrapper.IsInvalid)
                {
                    // Failed to create the index file -> fatal
                    fragmentHandleWrapper.Dispose();

                    return (ContentMode.None, null, null, false);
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

        public static (int errorCode, SafeFileHandle handle) Platform_CreateFile(string path, bool sparse = false)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                string decoratedFullFilePath = @"\\?\" + path;

                IntPtr existingFileHandle = PInvoke.Windows.NativeMethods.CreateFile(decoratedFullFilePath, PInvoke.Windows.NativeMethods.EFileAccess.GenericRead | PInvoke.Windows.NativeMethods.EFileAccess.GenericWrite | PInvoke.Windows.NativeMethods.EFileAccess.Delete, PInvoke.Windows.NativeMethods.EFileShare.Read | EFileShare.Write | EFileShare.Delete, IntPtr.Zero, PInvoke.Windows.NativeMethods.ECreationDisposition.CreateAlways, PInvoke.Windows.NativeMethods.EFileAttributes.Normal, IntPtr.Zero);
                int error = Marshal.GetLastWin32Error();

                if (existingFileHandle == IntPtr.Zero)
                {
                    return (error, new SafeFileHandle(existingFileHandle, true));
                }

                if (sparse)
                {
                    // TODO: Only do this if the file is not short? Technically yes, at the same time I will be using full streaming for short files anyway.
                    bool deviceIoResult = DeviceIoControl(existingFileHandle, (uint)EIOControlCode.FsctlSetSparse, 0, 0, 0, 0, out uint devideIoBytesReturned, 0);
                    int deviceIoError = Marshal.GetLastWin32Error();

                    if (deviceIoResult == false)
                    {
                        NativeMethods.CloseHandle(existingFileHandle);

                        // Failed to set the file as sparse -> fatal
                        return (deviceIoError, new SafeFileHandle());
                    }
                }

                return (error, new SafeFileHandle(existingFileHandle, true));
            }
            else
            {
                try
                {
                    return (0, File.OpenHandle(Platform_CanonicalizePath(path), FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite, FileOptions.None));
                }
                catch (FileNotFoundException)
                {
                    return (2, new());
                }
                catch (DirectoryNotFoundException)
                {
                    return (3, new());
                }
                catch (Exception)
                {
                    return (1, new());
                }
            }
        }

        public static (int errorCode, SafeFileHandle handle) Platform_OpenFile(string path)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                // TODO Use string builder from context?
                // TODO Force path with prefix already?

                string decoratedFullFilePath = @"\\?\" + path;

                IntPtr existingFileHandle = PInvoke.Windows.NativeMethods.CreateFile(decoratedFullFilePath, PInvoke.Windows.NativeMethods.EFileAccess.GenericRead | PInvoke.Windows.NativeMethods.EFileAccess.GenericWrite | PInvoke.Windows.NativeMethods.EFileAccess.Delete, PInvoke.Windows.NativeMethods.EFileShare.Read | EFileShare.Write | EFileShare.Delete, IntPtr.Zero, PInvoke.Windows.NativeMethods.ECreationDisposition.OpenExisting, PInvoke.Windows.NativeMethods.EFileAttributes.Normal, IntPtr.Zero);

                return (Marshal.GetLastWin32Error(), new SafeFileHandle(existingFileHandle, true));
            }
            else
            {
                int result = NativeMethodsLx.open(FragmentableFileAccessContext.Platform_CanonicalizePath(path), (int) (NativeMethodsLx.FileFlags.O_RDWR), 0);

                if (result >= 0)
                {
                    return (0, new SafeFileHandle(result, true));
                }

                // int lastError = Marshal.GetLastPInvokeError();
                int lastError = Marshal.GetLastSystemError();

                if (lastError != (int) NativeMethodsLx.IoResult.ENOENT)
                {
                    return (lastError, new());
                }

                string parentPath = Path.GetDirectoryName(path)!;
                NativeMethodsLx.T_NativeApi_Stat stat = new();

                if (NativeMethodsLx.stat(FragmentableFileAccessContext.Platform_CanonicalizePath(parentPath), ref stat) == 0)
                {
                    // All good, exists (maybe check it's a dir...)
                    return (2, new());
                }
                
                // lastError = Marshal.GetLastPInvokeError();
                lastError = Marshal.GetLastSystemError();
#warning TODO: Add traces + why am I passing "result" to the handle here? Seems like a bad idea?
                if (lastError == (int)NativeMethodsLx.IoResult.ENOENT)
                {
                    return (3, new SafeFileHandle(result, true));
                }

                return ((int) NativeMethodsLx.OSErrorCodeToSystemErrorCode((NativeMethodsLx.IoResult) lastError), new SafeFileHandle(result, true));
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

        protected override void Dispose(bool disposing)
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

        private void HandleExtentWrite2(byte[] content, int bytesToWrite, SafeFileHandle handle, FragmentIndexBlockLoadContext indexBlock, ulong oggset, bool dbgVerbose = false)
        {
            // m_Logger.LogTrace("HandleExtentWrite2: {path}: {offset}+{Length}", this.m_LocalPath, oggset, bytesToWrite);

            if (dbgVerbose)
            {
                // m_Logger.LogInformation("HandleExtentWrite2: {path}: {offset}+{Length}", this.m_LocalPath, oggset, bytesToWrite);
            }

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
                Platform_FlushFileBuffers(handle.ContentH);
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

        public static void Platform_FlushFileBuffers(SafeFileHandle? handle)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                NativeMethods.FlushFileBuffers(handle.DangerousGetHandle());
            }
            else
            {
                // Not supported on other platforms at the moment (!)
                int res = NativeMethodsLx.fsync((int) handle.DangerousGetHandle());
            }
        }
    }

    public class FragmentOffsetHelper
    {
        public static (ulong, ulong) GetStreamingBlockExtent(bool streamFullFile, ulong alignedBlockReadStartOffset)
        {
            if (streamFullFile)
            {
                return (0, ulong.MaxValue);
            }
            else
            {
                if (alignedBlockReadStartOffset < 1 * 1024 * 1024)
                {
                    // Use the default 64k?
                    return (alignedBlockReadStartOffset, FragmentableFileAccessContext.IoStreamingBlockSize);
                }
                else if ((alignedBlockReadStartOffset < 32 * 1024 * 1024))
                {
                    // Use 1 MB
                    return (alignedBlockReadStartOffset & (~((ulong) (1024 * 1024 - 1))), 1024 * 1024);
                }
                else
                {
                    // Use 16 MB
                    return (alignedBlockReadStartOffset & (~((ulong) (1024 * 1024 * 16 - 1))), 16 * 1024 * 1024);
                }
            }
        }
    }
}
