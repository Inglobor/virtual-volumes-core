using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Core.APIs;


namespace WW.VV.Core.Stores
{
    /// <summary>
    /// Shell for a frame-based storage manager.
    /// </summary>
    /// <remarks>
    /// Frames are being used by pending IO operations. A frame is only available for incoming requests for semi-fixed time span, then it gets superseded by next frame. Once superseded the frame needs to wait for all pending IO operations utilizing it and then it can be considered "done". 
    /// Completed frames are then treated as increments over a base content and get applied to it asynchronously.
    /// </remarks>
    public class StorageManager: IDisposable
    {
        private readonly string m_Root;

        public string RootPath => m_Root;

        public string StableContentRoot { get; init; }
        public string FrameContentRoot { get; init; }

        public ILogger Logger { get; init; }


        private Dictionary<string, ISerializableLayer> m_ContentLayers = new();

        private static bool s_KeepResolvedFrames = false;
        private static bool s_KeepResolvedFrameMeta = false;
        private static bool s_KeepResolvedFrameContent = false;

        private ulong m_Stats_Apply_TotalNumberOfSegments;
        private ulong m_Stats_Apply_TotalNumberOfSegmentReads;
        private ulong m_Stats_Apply_TotalNumberOfSegmentWrites;
        private ulong m_Stats_Apply_TotalNumberOfCopiedBytes;
        private ulong m_Stats_Apply_TotalNumberOfMovedFragments;
        private ulong m_Stats_Apply_TotalNumberOfMovedBytes;

        public static void SetKeepResolvedFrames(bool set)
        {
            s_KeepResolvedFrames = set;
        }
        public static void SetKeepResolvedFrames(bool? keepMeta, bool? keepContent)
        {
            s_KeepResolvedFrameMeta = keepMeta ?? s_KeepResolvedFrameMeta;
            s_KeepResolvedFrameContent = keepContent ?? s_KeepResolvedFrameContent;
        }

        public void RegisterLayer(ISerializableLayer layer)
        {
            Debug.Assert(m_ContentLayers.ContainsKey(layer.Name) == false);

            m_ContentLayers[layer.Name] = layer;
        }

        private ulong m_InitialFrameID;

        internal void Deserialize()
        {
            var frameIDs = GetValidFrameIDs(out ulong nextID);

            m_InitialFrameID = nextID;

            // Deserialization here = load all frames and then walk through them and collect per-layer information
            Dictionary<string, ILayerLoadContext> applyContexts = new();

            foreach (var layer in m_ContentLayers)
            {
                applyContexts[layer.Key] = layer.Value.CreateStorageLoadContext();
            }

            string manifestRootPath = GetStableLayerContentPath();
            HashSet<string> usedNames = new();

            if (Directory.Exists(manifestRootPath))
            {
                foreach (var path in Directory.GetDirectories(manifestRootPath))
                {
                    string layerIDFilePath = Path.Combine(path, "id");
                    string layerID = File.ReadAllText(layerIDFilePath);

                    ILayerLoadContext context = applyContexts[layerID];

                    string name = Path.GetFileName(path);

                    context.BindName(name);
                    context.AddBaseContent(path);

                    usedNames.Add(name);
                }
            }

            List<FrameContext> frames = new();

            foreach (var frameID in frameIDs)
            {
                FrameContext frame = FrameContext.Load(this, m_ContentLayers, FrameContentRoot, frameID);

                frames.Add(frame);
            }

            int nextNameID = 0;

            foreach (var context in applyContexts)
            {
                if (context.Value.HasName)
                {
                    continue;
                }

                while (true)
                {
                    string name = nextNameID++.ToString();

                    if (usedNames.Add(name))
                    {
                        context.Value.BindName(name);

                        break;
                    }
                }
            }

            // Apply frames

            // Index the content so it can be manipulated
            //            CreateContentImageIndex(stableContentManifest.Root, out Dictionary<ulong, ObjectDescriptor> index, out var parentalMap1);

            // Apply frames - just objects, from oldest to newest
            //Dictionary<ObjectPlacementKey, ObjectInitContext> modifiedObjects = new();
            //Dictionary<ulong, ulong> parentalMap = new();

            // I want to merge frame info with minimal overhead
            foreach (var frame in frames.OrderBy(x => x.ID))
            {
                frame.AddContentInfos(applyContexts);

                m_ApplicableFrames.AddLast(frame);
                m_LooseFrames.AddLast(frame);
            }

            foreach (var context in applyContexts)
            {
                context.Value.ResolveToLayer();
            }

            //............

            CreateInitialFrame();

            lock (m_Lock)
            {
                if (m_ApplicableFrames.Any() && (m_FrameApplicationTask == null))
                {
                    // NOTE: Move this out of the lock if the lock is contested
                    m_FrameApplicationTask = new Task(TryApplyFrames);
                    m_FrameApplicationTask.Start();
                }
            }
        }

        private string GetStableLayerContentPath()
        {
            return Path.Combine(StableContentRoot, "layers");
        }

        private IEnumerable<ulong> GetValidFrameIDs(out ulong nextValidFrameID)
        {
            List<ulong> ids = new();

            nextValidFrameID = 0;

            if (Directory.Exists(FrameContentRoot))
            {
                foreach (var frameDir in Directory.GetDirectories(FrameContentRoot))
                {
                    var name = Path.GetFileName(frameDir);

                    if (ulong.TryParse(name, out ulong id))
                    {
                        if (id >= nextValidFrameID)
                        {
                            nextValidFrameID = id + 1;
                        }

                        string frameStatusFilePath = FrameContext.GetStatusFilePath(FrameContentRoot, id);

                        if (File.Exists(frameStatusFilePath))
                        {
                            ids.Add(id);
                        }
                        else
                        {
                            // Nuke the folder -- TODO async
                            SvcRequestContentRemoval(frameDir, Logger);
                        }
                    }
                    else
                    {
                        // Nuke the folder -- TODO async
                        SvcRequestContentRemoval(frameDir, Logger);
                    }
                }
            }

            return ids;
        }

        public StorageManager(string root, WW.VV.Common.Configuration.Store configuration, ILogger? logger = null)
        {
            Logger = logger ?? NullLogger.Instance;

            m_Root = root;
            m_ForceApplyOnExit = configuration.ForceApplyOnTermination;

            StableContentRoot = Path.Combine(m_Root, "compacted");
            FrameContentRoot = Path.Combine(m_Root, "frames");

            m_MinimalFrameDuration = configuration.FrameSpan;
        }

        internal void Initialize(Volume volume)
        {
            m_Volume = volume;
        }

        internal void Uninitialize()
        {
            Logger.LogInformation("Storage manager stats:");
            Logger.LogInformation("\tTotal frame segments processed in apply: {Count}", m_Stats_Apply_TotalNumberOfSegments);
            Logger.LogInformation("\tTotal frame segment reads in apply: {Count}", m_Stats_Apply_TotalNumberOfSegmentReads);
            Logger.LogInformation("\tTotal frame segment writes in apply: {Count}", m_Stats_Apply_TotalNumberOfSegmentWrites);
            Logger.LogInformation("\tTotal frame bytes copied in apply: {Count}", m_Stats_Apply_TotalNumberOfCopiedBytes);
            Logger.LogInformation("\tTotal frame fragments moved in apply: {Count}", m_Stats_Apply_TotalNumberOfMovedFragments);
            Logger.LogInformation("\tTotal frame bytes moved in apply: {Count}", m_Stats_Apply_TotalNumberOfMovedBytes);
        }

        private FrameContext? m_CurrentFrame;
        private DateTime m_CurrentFrameDeadline;
        private readonly TimeSpan m_MinimalFrameDuration;

        private readonly Queue<FrameContext> m_UnsavedFrames = new();

        /// <summary>
        /// All frames which are currently defined and alive in the manager, ordered from oldest to newest (most-recent), id est newest are appended to the back.
        /// </summary>
        private readonly LinkedList<FrameContext> m_LooseFrames = new();
        /// <summary>
        /// Immutable copy of 'loose frames' set with inverted order -> directly usable for enumeration when looking for content.
        /// </summary>
        private IReadOnlyList<FrameContext> m_AvailableLooseFrames = new List<FrameContext>();

        /// <summary>
        /// All frames which are currently defined and can be compacted, ordered from oldest to newest (most-recent).
        /// </summary>
        /// <remarks>This is a subset of loose frames since loose frames may include currently pending frame.</remarks>
#warning TODO: it might be a good idea to ditch applicable frames and just use loose collection for everything.
        private readonly LinkedList<FrameContext> m_ApplicableFrames = new();

        private Volume m_Volume;

        private readonly object m_Lock = new();

        private Task? m_FrameMaintenanceTask;
        private readonly object m_MaintenanceTaskLock = new();

        public void OnBackgroundTasksTick()
        {
            lock (m_MaintenanceTaskLock)
            {
                // TODO: Only do this if not terminating

                if (m_FrameMaintenanceTask == null)
                {
                    m_FrameMaintenanceTask = Task.Run(() => DoFrameMaintenance());
                }
            }
        }

        /// <summary>
        /// Forces new frame.
        /// </summary>
        /// <remarks>
        /// This is used to ensure pending frame content gets flushed.
        /// </remarks>
        public void ForceFrame()
        {
            TryCloseFrame(true, true);
        }

        private void DoFrameMaintenance()
        {
            TryCloseFrame(false, true);

            lock (m_MaintenanceTaskLock)
            {
                m_FrameMaintenanceTask = null;
            }
        }
        private void TryCloseFrame(bool forceClosing = false, bool createNextFrame = true)
        {
            DateTime timeStamp = DateTime.UtcNow;
            ulong frameId = 0;

            lock (m_Lock)
            {
                if (m_CurrentFrame == null)
                {
                    return;
                }

                if ((forceClosing == false) && (timeStamp < m_CurrentFrameDeadline))
                {
                    // Keep the frame open
                    return;
                }

                if ((m_CurrentFrame.IsDirty == false) && (forceClosing == false))
                {
                    // Current frame does not contain anything, keep using it for next span.
                    m_CurrentFrameDeadline = timeStamp.Add(m_MinimalFrameDuration);

                    return;
                }

                // Supersede this frame - subsequent content is to go to next frame
                FrameContext frameToClose = m_CurrentFrame;
                // Create next frame upfront as it currently involves IO and thus may fail
                FrameContext? nextFrame = (createNextFrame ? new FrameContext(this, frameToClose.ID + 1) : null);

                if (frameToClose.IsDirty)
                {
                    m_UnsavedFrames.Enqueue(frameToClose);
                }

                m_CurrentFrame = null;
                frameToClose.Close();
                frameId = frameToClose.ID;

                if (createNextFrame)
                {
                    m_CurrentFrameDeadline = timeStamp.Add(m_MinimalFrameDuration);
                    m_CurrentFrame = nextFrame;

                    m_LooseFrames.AddLast(nextFrame!);
                    m_AvailableLooseFrames = m_LooseFrames.Reverse().ToList();
                }

                if (m_FrameFinalizationTask == null)
                {
                    // NOTE: Move this out of the lock if the lock is contested
                    m_FrameFinalizationTask = new Task(FinalizeFrames);
                    m_FrameFinalizationTask.Start();
                }
            }

            Logger.LogInformation("Closed frame '{Frame}'", frameId);

            if (createNextFrame)
            {
                Logger.LogInformation("Created frame '{Frame}'", frameId + 1);
            }
        }
        public void CreateInitialFrame()
        {
#warning Call this after init
            lock (m_Lock)
            {
                ulong nextID = (m_LooseFrames.Any() ? m_LooseFrames.Last().ID + 1 : m_InitialFrameID);

                m_CurrentFrame = new FrameContext(this, nextID);
                m_LooseFrames.AddLast(m_CurrentFrame);

#warning TODO method?
                m_AvailableLooseFrames = m_LooseFrames.Reverse().ToList();

                m_CurrentFrameDeadline = DateTime.UtcNow.Add(m_MinimalFrameDuration);
            }
        }

        /// <summary>
        /// This is a task procedure which checks closed frames for completion status and ensures completed frames get dumped to permanent storage.
        /// </summary>
        private void FinalizeFrames()
        {
            // TODO Change this to single interation per task and keep track of progress in members?
            while (true)
            {
                // Get frame to process
                FrameContext? frameToProcess = null;

                lock (m_Lock)
                {
                    if (m_UnsavedFrames.Any() == false)
                    {
                        // Nothing to do, end the task
                        m_FrameFinalizationTask = null;

                        return;
                    }

                    frameToProcess = m_UnsavedFrames.Peek();
                }

                // Finalize the frame
                if (frameToProcess.Complete())
                {
                    lock (m_Lock)
                    {
                        m_ApplicableFrames.AddLast(frameToProcess);
                        m_UnsavedFrames.Dequeue();

                        if (((disposingValue == false) || m_ForceApplyOnExit) && (m_FrameApplicationTask == null))
                        {
                            // NOTE: Move this out of the lock if the lock is contested
                            m_FrameApplicationTask = new Task(TryApplyFrames);
                            m_FrameApplicationTask.Start();
                        }
                    }
                }
                else
                {
                    // Abort
                    Logger.LogError("Failed to complete frame {FrameID}, aborting completion task", frameToProcess.ID);

                    m_FrameFinalizationTask = null;

                    return;
                }
            }
        }

        private bool m_ForceApplyOnExit = false;

        private void TryApplyFrames()
        {
            using IoRequestContext ioRequestContext = m_Volume.CreateIoRequestContext();

            List<FrameContext> contextsToApply;

            lock (m_Lock)
            {
                if (disposingValue && (m_ForceApplyOnExit == false))
                {
                    return;
                }

                contextsToApply = m_ApplicableFrames.ToList();
            }

            bool appliedSuccessfully;

            try
            {
                appliedSuccessfully = ApplyFrames(ioRequestContext, contextsToApply);
            }
            catch (Exception ex)
            {
                Logger.LogError("Failed to apply frame(s) '{Frames}': {Ex}", string.Join(", ", contextsToApply.Select(c => c.ID)), ex);

                appliedSuccessfully = false;
            }

            lock (m_Lock)
            {
                if (appliedSuccessfully)
                {
                    foreach (var context in contextsToApply)
                    {
                        m_ApplicableFrames.Remove(context);
                    }

                    if (contextsToApply.Any())
                    {
                        m_LastFrameApplied = contextsToApply.Last().ID;
                    }
                }

                if (appliedSuccessfully && m_ApplicableFrames.Any())
                {
                    if (m_FrameApplicationTask == null)
                    {
                        m_FrameApplicationTask = new Task(TryApplyFrames);
                        m_FrameApplicationTask.Start();
                    }
                    else
                    {
                        var currentTask = m_FrameApplicationTask;

                        m_FrameApplicationTask = currentTask.ContinueWith((t) => TryApplyFrames());
                    }
                }
                else
                {
                    m_FrameApplicationTask = null;
                }
            }
        }

        struct BlockApplyContext
        {
            public bool Resolved { get; internal set; }
            public FileBlockKey Key { get; internal set; }
            public FileBlockSourceContext Source { get; internal set; }
        }

        private bool ApplyFrames(IoRequestContext ioRequestContext, List<FrameContext> contextsToApply)
        {
            if (contextsToApply.Any() == false)
            {
                return true;
            }

            Logger.LogInformation("Applying frame(s) '{Frames}'", string.Join(", ", contextsToApply.Select(c => c.ID)));

            Dictionary<string, ILayerMergeContext> applyContexts = new();

            foreach (var layer in m_ContentLayers)
            {
                applyContexts[layer.Key] = layer.Value.CreateStorageMergeContext();
            }

            string manifestRootPath = GetStableLayerContentPath();
            HashSet<string> usedNames = new();

            if (Directory.Exists(manifestRootPath))
            {
                foreach (var path in Directory.GetDirectories(manifestRootPath))
                {
                    string layerIDFilePath = Path.Combine(path, "id");
                    string layerID = File.ReadAllText(layerIDFilePath);

                    ILayerMergeContext context = applyContexts[layerID];

                    string name = Path.GetFileName(path);

                    context.BindName(name);
                    context.AddBaseContent(path);

                    usedNames.Add(name);
                }
            }

            // Apply frames
            int nextNameID = 0;

            foreach (var context in applyContexts)
            {
                if (context.Value.HasName)
                {
                    continue;
                }

                while (true)
                {
                    string name = nextNameID++.ToString();

                    if (usedNames.Add(name))
                    {
                        context.Value.BindName(name);

                        break;
                    }
                }
            }

            // Index the content so it can be manipulated

            // Apply frames - just objects, from oldest to newest

            // I want to merge frame info with minimal overhead
            foreach (var frame in contextsToApply.OrderBy(x => x.ID))
            {
                frame.AddContentInfos(applyContexts);
            }

            List<ulong> obsoleteFileIDs = new();

            foreach (var context in applyContexts)
            {
                context.Value.ResolveManifest(m_Volume.Logger, manifestRootPath, obsoleteFileIDs);
            }

            // Apply frame content on base store
            //#error TODO: This is wrong: needs to be keyed to file only, and I only want latest. I need to link this to source of the content ~ instance & offset (or just instance and repeat lookup)

            //HashSet<ContentBlockApplicationContext> blockApplicationIndex = new();

            //foreach (var frame in contextsToApply.OrderByDescending(f => f.ID))
            //{
            //    frame.AddContentInfo(blockApplicationIndex);
            //}

            FrameApplicationContext xcontext = new();

            xcontext.RegisterFrames(contextsToApply);

            byte[] buffer = new byte[CacheBlock.FixedSize * 256];       // Using 1 MB for maybe more efficient compaction test
            var ordered = xcontext.ToList().GroupBy(x => x.Key.FileID);

            foreach (var entry in ordered)
            {
                var storageObject = this.m_Volume.BlockStore.GetStorageObject(ioRequestContext, entry.Key);
                ulong maxOffset = entry.Max(x => x.Key.BlockOffset) + 4096;

                storageObject.ReserveLength(maxOffset);

                var streamBlocks = entry.Where(e => e.Source.StreamInfo.Fragmented == false).OrderBy(e => e.Source.StreamInfo.Segment).Select(pair => new BlockApplyContext() { Key = pair.Key, Source = pair.Source, Resolved = false }).ToList();

                var fragmentBlocks = entry.Where(e => e.Source.StreamInfo.Fragmented).OrderBy(e => e.Key.BlockOffset).Select(pair => new BlockApplyContext() { Key = pair.Key, Source = pair.Source, Resolved = false }).ToList();

                m_Stats_Apply_TotalNumberOfSegments += (ulong) (streamBlocks.Count + fragmentBlocks.Count);

                // Move moveable blocks in fragments
                if (MoveFragments(ioRequestContext, entry.Key, fragmentBlocks) == false)
                {
                    Logger.LogWarning("Failed to move fragments, aborting frame merge");

                    return false;
                }

                // Copy blocks which cannot be moved
                CopyImmoveableBlocks(buffer, storageObject, streamBlocks, fragmentBlocks);
            }

            // TODO: ^ should also take care of file removal and trimming/incomplete blocks/...

            // Remove the frames. Frames may still be in use based on their ref counts -> disposal/physical removal needs to be synchronized. Also, a frame is now fully part of the baseline -> I want to make sure I don't try to apply it ever again.

            // Invalidating from oldest first, in case of a fault
            foreach (var frame in contextsToApply.OrderBy(f => f.ID))
            {
                frame.Invalidate();
            }

            // Nuke unreferenced files
            // TODO: There needs to be a global/startup job to check for these as well!!!
            foreach (var obsoleteFileID in obsoleteFileIDs)
            {
                bool removed = this.m_Volume.BlockStore.DestroyStorageObject(ioRequestContext, obsoleteFileID);

                if (removed == false)
                {
                    Logger.LogWarning("Storage manager: possibly failed to remove obsolete file object '{ID}'", obsoleteFileID);
                }
            }

            lock (m_Lock)
            {
                foreach (var frame in contextsToApply)
                {
                    m_LooseFrames.Remove(frame);
                    m_ApplicableFrames.Remove(frame);
                }

#warning TODO method?
                m_AvailableLooseFrames = m_LooseFrames.Reverse().ToList();
            }

            // Physically destroy those frames -- this can be done in asynchronous manner with respect to "this code" if need be ("send it to garbage service")
            foreach (var frame in contextsToApply)
            {
                while (frame.HasUsageRef())
                {
                    Thread.Yield();
                }

                string frameContent = frame.GetFramePath();
                    
                frame.Dispose();
                SvcRequestContentRemoval(frameContent, Logger);
            }

            Logger.LogInformation("Applied frame(s) '{Frames}'", string.Join(", ", contextsToApply.Select(c => c.ID)));

            return true;
        }

        private bool MoveFragments(IoRequestContext ioRequestContext, ulong contentKey, List<BlockApplyContext> blocks)
        {
            int blockIndex = 0;

            while (blockIndex < blocks.Count)
            {
                BlockApplyContext context = blocks[blockIndex];
                FileStorageFragment? fragment = FileBlockLocator.GetFragmentForOffset(context.Key.BlockOffset);

                if (fragment == null)
                {
                    blockIndex++;

                    continue;
                }

                // Check whether the fragment is fully covered by blocks from single source here
                int blocksPerFragment = (int)(fragment.Value.Length / CacheBlock.FixedSize);
                int terminalBlockIndex = blockIndex + blocksPerFragment;

                if (CheckFragmentIsCovered(blocks, blockIndex, context, fragment.Value, blocksPerFragment, terminalBlockIndex))
                {
                    for (int coveredBlockIndex = blockIndex; coveredBlockIndex < terminalBlockIndex; ++coveredBlockIndex)
                    {
                        var bl = blocks[coveredBlockIndex];

                        bl.Resolved = true;
                        blocks[coveredBlockIndex] = bl;
                    }

                    m_Stats_Apply_TotalNumberOfMovedFragments++;
                    m_Stats_Apply_TotalNumberOfMovedBytes += fragment.Value.Length;

                    // Move the block
                    FragmentMoveResult moveResult = context.Source.SourceContext.MoveFragment(ioRequestContext, contentKey, fragment.Value.FragmentId, this.m_Volume.BlockStore);

                    if (moveResult == FragmentMoveResult.Failed)
                    {
                        Logger.LogCritical("Could not move content fragment ({ID}), aborting frame apply pass", new UInt128(contentKey, fragment.Value.FragmentId).ToString("x"));

                        return false;
                    }
                    else
                    {
                        Logger.LogTrace("Moved content fragment {ID}", new UInt128(contentKey, fragment.Value.FragmentId).ToString("x"));
                    }

                    blockIndex += blocksPerFragment;
                }
                else
                {
                    blockIndex++;
                }
            }

            return true;
        }

        private bool CheckFragmentIsCovered(List<BlockApplyContext> blocks, int blockIndex, BlockApplyContext context, FileStorageFragment fragment, int blocksPerFragment, int terminalBlockIndex)
        {
            if ((fragment.StartOffset == context.Key.BlockOffset) && (terminalBlockIndex <= blocks.Count))
            {
                ulong nextOffset = fragment.StartOffset + CacheBlock.FixedSize;
                InFrameLayerContext source = context.Source.SourceContext;

                for (int fragmentBlockIndex = 1; fragmentBlockIndex < blocksPerFragment; ++fragmentBlockIndex)
                {
                    BlockApplyContext currentContext = blocks[blockIndex + fragmentBlockIndex];

                    if ((object.ReferenceEquals(currentContext.Source.SourceContext, source) == false)
                        || (currentContext.Key.BlockOffset != nextOffset))
                    {
                        return false;
                    }

                    nextOffset += CacheBlock.FixedSize;
                }

                return true;
            }
            else
            {
                return false;
            }
        }
        private void CopyImmoveableBlocks(byte[] buffer, IStorageObject storageObject, List<BlockApplyContext> streamBlocks, List<BlockApplyContext> fragmentBlocks)
        {
            // CopyImmoveableBlocksIndividually(buffer, storageObject, streamBlocks, fragmentBlocks);
            CopyImmoveableBlocksWithAggregation(buffer, storageObject, streamBlocks, fragmentBlocks);
        }

        private void CopyImmoveableBlocksIndividually(byte[] buffer, IStorageObject storageObject, List<BlockApplyContext> streamBlocks, List<BlockApplyContext> fragmentBlocks)
        {
            foreach (var item in streamBlocks)
            {
                bool result = item.Source.SourceContext.ReadContentAtOffset(buffer, 0, CacheBlock.FixedSize, out uint bytesRead, item.Source.StreamInfo.Segment);
                Debug.Assert(result);

                bool writeResult = storageObject.Write(buffer, item.Key.BlockOffset, bytesRead, out SystemErrorCode errorCode, Logger);

                Debug.Assert(writeResult);
            }

            foreach (var item in fragmentBlocks)
            {
                if (item.Resolved)
                {
                    continue;
                }

                m_Stats_Apply_TotalNumberOfSegmentReads++;
                m_Stats_Apply_TotalNumberOfCopiedBytes += CacheBlock.FixedSize;

                // Get fragment in question and dump it to store object - byte-by-byte, no opt atm
                bool readResult = item.Source.SourceContext.ReadContent(item.Key, buffer, CacheBlock.FixedSize, out uint bytesRead, out bool skip);

                // TODO: Error/skip handling

                m_Stats_Apply_TotalNumberOfSegmentWrites++;

                bool writeResult = storageObject.Write(buffer.AsSpan(0, (int)bytesRead), item.Key.BlockOffset, (uint)bytesRead, out SystemErrorCode errorCode1, Logger);
            }

        }

        private void CopyImmoveableBlocksWithAggregation(byte[] buffer, IStorageObject storageObject, List<BlockApplyContext> streamBlocks, List<BlockApplyContext> fragmentBlocks)
        {
            FrameStreamReadState readState = new();
            FileContentState writeState = new();

            foreach (var item in streamBlocks)
            {
                Debug.Assert(item.Resolved == false);

                // The invariant is that I have zero or more segments read in the buffer, which is being tracked by writeState, and zero or more segments fitting right after current write state segments tracked in readState.
                // Every iteration _has_ to register the block read to buffer 
                if ((CanFitSegment(buffer.Length, writeState.ContinuousSegmentsWriteable, readState.ContinuousSegmentsReadable) == false) || (readState.ContinuousSegmentsReadable > 0 && CanAppend(readState.NextFileContentOffset, item.Key.BlockOffset) == false) ||
                  (readState.ContinuousSegmentsReadable == 0 && writeState.ContinuousSegmentsWriteable > 0 && CanAppend(writeState.FileContentNextOffset, item.Key.BlockOffset) == false))
                {
                    // Buffer is full or not compatible, flush current read and then flush the write state
                    // TODO: Return value
                    bool result0 = readState.ResolveAggregatedIo(buffer, writeState.ContinuousBytesWriteableAligned, out uint bytesRead0);

                    m_Stats_Apply_TotalNumberOfSegmentReads++;
                    m_Stats_Apply_TotalNumberOfCopiedBytes += bytesRead0;

                    Debug.Assert(result0);

                    writeState.AddSegmentsToContinuousWrite(readState.FileContentStartingOffset, readState.ContinuousSegmentsReadable, bytesRead0);
                    readState.Reset();

                    bool writeResult1 = storageObject.Write(buffer.AsSpan(0, (int)writeState.TotalBytesRead), writeState.FileContentStartingOffset, (uint)writeState.TotalBytesRead, out SystemErrorCode errorCode1, Logger);

                    m_Stats_Apply_TotalNumberOfSegmentWrites++;

                    Debug.Assert(writeResult1);

                    writeState.Reset();
                }

                // Check whether the item follows can be appended to current continuous read
                if (readState.TryAddSegmentToContinuousRead(item.Source.SourceContext, item.Key.BlockOffset, item.Source.StreamInfo.Segment, (uint)buffer.Length - writeState.ContinuousBytesWriteable))
                {
                    // The block will be read as part of continuous read
                    continue;
                }

                // Read the continuous block
                // TODO: Return value
                bool result = readState.ResolveAggregatedIo(buffer, writeState.ContinuousBytesWriteableAligned, out uint bytesRead);

                m_Stats_Apply_TotalNumberOfSegmentReads++;
                m_Stats_Apply_TotalNumberOfCopiedBytes += bytesRead;

                Debug.Assert(result);

                writeState.AddSegmentsToContinuousWrite(readState.FileContentStartingOffset, readState.ContinuousSegmentsReadable, bytesRead);

                // bool writeResult = storageObject.Write(buffer, item.Key.BlockOffset, bytesRead, out SystemErrorCode errorCode);
                // bool writeResult = storageObject.Write(buffer.AsSpan(0, (int)bytesRead), readState.FileContentStartingOffset, bytesRead, out SystemErrorCode errorCode);

                // m_Stats_Apply_TotalNumberOfSegmentWrites++;

                // Debug.Assert(writeResult);

                readState.Reset();
                // writeState.Reset();

                if (readState.TryAddSegmentToContinuousRead(item.Source.SourceContext, item.Key.BlockOffset, item.Source.StreamInfo.Segment, (uint)buffer.Length) == false)
                {
                    Debug.Assert(false);
                }

            }

            if (readState.ContinuousBytesReadable > 0)
            {
                bool result = readState.ResolveAggregatedIo(buffer, writeState.ContinuousBytesWriteableAligned, out uint bytesRead);

                m_Stats_Apply_TotalNumberOfSegmentReads++;
                m_Stats_Apply_TotalNumberOfCopiedBytes += bytesRead;

                // TODO: Return value
                // bool result = item.Source.SourceContext.ReadContentAtOffset(buffer, CacheBlock.FixedSize, out uint bytesRead, item.Source.StreamInfo);
                Debug.Assert(result);

                writeState.AddSegmentsToContinuousWrite(readState.FileContentStartingOffset, readState.ContinuousSegmentsReadable, bytesRead);
            }

            if (writeState.ContinuousBytesWriteable > 0)
            { 
                // bool writeResult = storageObject.Write(buffer, item.Key.BlockOffset, bytesRead, out SystemErrorCode errorCode);
                //bool writeResult = storageObject.Write(buffer.AsSpan(0, (int) bytesRead), readState.FileContentStartingOffset, bytesRead, out SystemErrorCode errorCode);

                bool writeResult = storageObject.Write(buffer.AsSpan(0, (int)writeState.TotalBytesRead), writeState.FileContentStartingOffset, (uint)writeState.TotalBytesRead, out SystemErrorCode errorCode1, Logger);

                m_Stats_Apply_TotalNumberOfSegmentWrites++;

                Debug.Assert(writeResult);
            }

            foreach (var item in fragmentBlocks)
            {
                if (item.Resolved)
                {
                    continue;
                }

                // Get fragment in question and dump it to store object - byte-by-byte, no opt atm
                bool readResult = item.Source.SourceContext.ReadContent(item.Key, buffer, CacheBlock.FixedSize, out uint bytesRead, out bool skip);

                m_Stats_Apply_TotalNumberOfSegmentReads++;
                m_Stats_Apply_TotalNumberOfCopiedBytes += bytesRead;

                // TODO: Error/skip handling

                m_Stats_Apply_TotalNumberOfSegmentWrites++;

                bool writeResult = storageObject.Write(buffer.AsSpan(0, (int)bytesRead), item.Key.BlockOffset, (uint) bytesRead, out SystemErrorCode errorCode1, Logger);
            }
        }

        private bool CanAppend(ulong nextFileContentOffset, ulong blockOffset)
        {
            return (nextFileContentOffset == blockOffset);
        }

        private bool CanFitSegment(int length, uint continuousSegmentsWriteable, uint continuousSegmentsReadable)
        {
            return ((continuousSegmentsReadable + continuousSegmentsWriteable + 1) * CacheBlock.FixedSize <= length);
        }

        struct FileContentState
        {
            public ulong FileContentStartingOffset { get; set; }
            public ulong FileContentNextOffset => FileContentStartingOffset + ContinuousBytesWriteable;

            //public ulong StreamReadStartSegment { get; set; }
            public uint ContinuousSegmentsWriteable { get; set; }

            // private InFrameLayerContext? m_CurrentSourceContext;

            // public ulong StreamReadStartOffset => StreamReadStartSegment * CacheBlock.FixedSize;
            public uint ContinuousBytesWriteable => ContinuousSegmentsWriteable * CacheBlock.FixedSize;
            public uint ContinuousBytesWriteableAligned => (((ContinuousBytesWriteable + CacheBlock.FixedSize - 1) / CacheBlock.FixedSize) * CacheBlock.FixedSize);

            //public ulong NextStreamReadSegment => StreamReadStartSegment + ContinuousSegmentsWriteable;
            //public ulong NextStreamReadOffset => StreamReadStartOffset + ContinuousBytesWriteable;
            //public ulong NextFileContentOffset => FileContentStartingOffset + ContinuousBytesWriteable;

            public int TotalBytesRead {get;set; }

            internal void Reset()
            {
                // m_CurrentSourceContext = null;
                ContinuousSegmentsWriteable = 0;
            }

            internal void AddSegmentsToContinuousWrite(ulong fileContentStartingOffset, uint continuousSegmentsReadable, uint bytesRead)
            {
                if (ContinuousSegmentsWriteable == 0)
                {
                    FileContentStartingOffset = fileContentStartingOffset;
                }

                TotalBytesRead = (int)ContinuousBytesWriteableAligned + (int) bytesRead;
                ContinuousSegmentsWriteable += continuousSegmentsReadable;
            }
        }

        struct FrameStreamReadState
        {
            public ulong FileContentStartingOffset { get; set; }

            public ulong StreamReadStartSegment { get; set; }
            public uint ContinuousSegmentsReadable { get; set; }

            private InFrameLayerContext? m_CurrentSourceContext;

            public ulong StreamReadStartOffset => StreamReadStartSegment * CacheBlock.FixedSize;
            public uint ContinuousBytesReadable => ContinuousSegmentsReadable * CacheBlock.FixedSize;

            public ulong NextStreamReadSegment => StreamReadStartSegment + ContinuousSegmentsReadable;
            public ulong NextStreamReadOffset => StreamReadStartOffset + ContinuousBytesReadable;
            public ulong NextFileContentOffset => FileContentStartingOffset + ContinuousBytesReadable;

            internal bool TryAddSegmentToContinuousRead(InFrameLayerContext sourceContext, ulong fileOffset, ulong sourceStreamSegment, uint maxSize)
            {
                if (m_CurrentSourceContext == null)
                {
                    m_CurrentSourceContext = sourceContext;
                    StreamReadStartSegment = sourceStreamSegment;
                    FileContentStartingOffset = fileOffset;
                    ContinuousSegmentsReadable = 1;

                    return true;
                }

                // return false;

                if (object.ReferenceEquals(m_CurrentSourceContext, sourceContext) == false)
                {
                    // Current read is from different source than aggregate so far
                    return false;
                }

                if (sourceStreamSegment != NextStreamReadSegment)
                {
                    // Current read would start from different offset of the source than the one following last one
                    return false;
                }

                if (fileOffset != NextFileContentOffset)
                {
                    // Current file content does not follow the one aggregated so far
                    return false;
                }

                if (ContinuousBytesReadable + CacheBlock.FixedSize > maxSize)
                {
                    // The read would be too large
                    return false;
                }

                ContinuousSegmentsReadable += 1;

                return true;
            }

            internal bool ResolveAggregatedIo(byte[] buffer, uint offset, out uint bytesRead)
            {
                return m_CurrentSourceContext!.ReadContentAtOffset(buffer, (int) offset, ContinuousBytesReadable, out bytesRead, StreamReadStartSegment);
            }

            internal void Reset()
            {
                m_CurrentSourceContext = null;
            }
        }

        private void SvcRequestContentRemoval(string content, ILogger logger)
        {
            try
            {
                TryRemoveContentDirectly(content);
            }
            catch (Exception e)
            {
                logger.LogWarning("Could not delete folder '{Path}': {Error}", content, e);
            }
        }
        private void TryRemoveContentDirectly(string content)
        {
            if (s_KeepResolvedFrames)
            {
                return;
            }

            if (s_KeepResolvedFrameMeta || s_KeepResolvedFrameContent)
            {
                var targets = Directory.EnumerateFiles(content, "*", SearchOption.AllDirectories);

                if (s_KeepResolvedFrameMeta == false)
                {
                    foreach (var file in targets.Where(f => f.EndsWith(".json")))
                    {
                        File.Delete(file);
                    }
                }

                if (s_KeepResolvedFrameContent == false)
                {
                    foreach (var file in targets.Where(f => f.EndsWith("stream")))
                    {
                        File.Delete(file);
                    }
                }
            }
            else
            {
                Directory.Delete(content, true);
            }
        }

        private ulong? m_LastFrameApplied;

        private Task? m_FrameFinalizationTask;
        private Task? m_FrameApplicationTask;
        private bool disposedValue;
        private bool disposingValue;

        public FrameContext.IoOpContext AcquireStorageContext(IoRequestContext context)
        {
            lock (m_Lock)
            {
                return m_CurrentFrame.BeginIO(context);
            }
        }
        public void ReleaseStorageContext(IoRequestContext ioRequestContext, IIoOpContext context)
        {
            context.Release(ioRequestContext);
        }

        public bool TryRead(ISerializableLayer layer, ulong fileID, byte[] bytes, ulong offset, uint length, out uint bytesRead)
        {
            FrameContext? target = null;
            FileBlockKey key = new(fileID, offset);

            lock (m_Lock)
            {
#warning TODO: Might not want to do all this within a lock scope?
                foreach (var frame in m_AvailableLooseFrames)
                {
                    if (frame.ContainsContent(layer, key))
                    {
                        target = frame;

                        break;
                    }
                }

                if (target == null)
                {
                    bytesRead = 0;

                    return false;
                }

                target.AddUsageRef();
            }

            try
            {
                return target.ReadContent(layer, key, bytes, length, out bytesRead);
            }
            finally
            {
                target.RemoveUsageRef();
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                disposingValue = true;

                if (disposing)
                {
                    // Wait for pending things
                    TryCloseFrame(true, false);

                    Task? task;

                    lock (m_MaintenanceTaskLock)
                    {
                        task = m_FrameMaintenanceTask;
                    }

                    task?.Wait();

                    while (true)
                    {
                        lock (m_Lock)
                        {
                            task = m_FrameFinalizationTask;
                        }

                        if (task == null)
                        {
                            break;
                        }

                        task.Wait();
                    }

                    while (true)
                    {
                        lock (m_Lock)
                        {
                            task = m_FrameApplicationTask;

                            if ((task == null) || (task.IsCompleted))
                            {
                                break;
                            }
                        }

                        task.Wait();
                    }

                    foreach (var frame in m_LooseFrames)
                    {
                        frame.Dispose();
                    }
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
                disposingValue = false;
            }
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }

    public struct FileStorageFragment
    {
        public ulong FragmentId { get; set; }

        public ulong StartOffset { get; set; }
        public ulong Length { get; set; }
        public ulong EndOffset => StartOffset + Length;

        public static FileStorageFragment Zero => new() { FragmentId = 0, StartOffset = 0, Length = FileBlockLocator.BaseSizeUnit };
    }

    public struct FileBlockLocator
    {
        /// <summary>
        /// Numerical index of a segment containing this block.
        /// </summary>
        public ulong FragmentId { get; set; }
        /// <summary>
        /// Offset of the block within current segment.
        /// </summary>
        public ulong InFragmentOffset { get; set; }

        // Fragment schema is fixed and depends solely on file offsets - like, 0-1 MB = shared stream, 1-40 MB = 1 MB blocks, 40-400 MB = 10 MB blocks, 400-4000 MB = 100 MB blocks etc.
        public const ulong BaseSizeUnit = 1024 * 1024;
        //public const ulong BaseSizeUnit = 1024 * 1024 * 1024;
        const int BitsPerTier = 4;
        const uint FragmentsPerTier = (1 << BitsPerTier);
        const int Tiers = 2;

        /// <summary>
        /// Computes block locator from file offset.
        /// </summary>
        /// <param name="fileOffset">Byte offset of the file block to compute the locator for.</param>
        /// <returns>Locator identifying the file block's source segment when fragmented.</returns>
        /// <exception cref="NotImplementedException"></exception>
        public static FileBlockLocator? GetLocatorForOffset(ulong fileOffset)
        {
            FileStorageFragment? fragment = GetFragmentForOffset(fileOffset);

            if (fragment == null)
            {
                return null;
            }

            return new()
            {
                FragmentId = fragment.Value.FragmentId,
                InFragmentOffset = fileOffset - fragment.Value.StartOffset
            };
        }

        public static FileStorageFragment? GetFragmentForOffset(ulong fileOffset)
        {
            if (fileOffset < BaseSizeUnit)
            {
                // Offset is below minimum fragment size
                return null;
            }

            ulong lastTierCeiling = BaseSizeUnit;
            int tier = 0;

            while (true)
            {
                if (tier < Tiers)
                {
                    ulong tierCeiling = lastTierCeiling * FragmentsPerTier;

                    if (fileOffset >= tierCeiling)
                    {
                        ++tier;
                        lastTierCeiling = tierCeiling;

                        continue;
                    }
                }

                ulong tierFragmentSize = lastTierCeiling;
                ulong fragmentIndex = (fileOffset / tierFragmentSize);

                return new()
                {
                    FragmentId = fragmentIndex << (tier * BitsPerTier),
                    StartOffset = fragmentIndex * tierFragmentSize,
                    Length = tierFragmentSize
                };
            }
        }
    }

    public enum FragmentMoveResult
    {
        Success,
        NotFound,
        Failed
    }
}
