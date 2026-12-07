using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

using System;
using System.Diagnostics;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;

using WW.Common.IO;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.PInvoke.Linux;
using WW.VV.Content.Perforce.ContentServer.PInvoke.Windows;
using WW.VV.Content.Perforce.ContentServer.Standard;

using static WW.VV.Core.Stores.OnDemandStore;

namespace WW.VV.Core.Stores
{
    class InFrameLayerContext: IDisposable
    {
        public ISerializableLayer m_Layer;

        public readonly HashSet<ISerializableObject> m_UnserializedChangedObjects = new();
        public readonly HashSet<RemovedObjectInfo> m_DeletedObjects = new();

        public readonly HashSet<ISerializableObject> m_PendingSerializationChangedObjects = new();

        private FrameContext m_Owner;

        public ILayerSerializationContext m_SerializationContext;

        private SafeFileHandle m_FileHandle;

        // private StreamWriter dbg_LogFile;
        private string dbg_LogFilePath;
        private object dbg_Lock = new();

        private void Dbg_LogMessage(string message)
        {
            while (true)
            {
                try
                {
                    lock (dbg_Lock)
                    {
                        // dbg_LogFile.WriteLine(message);
                        File.AppendAllText(dbg_LogFilePath, message + "\n");
                    }

                    break;
                }
                catch
                {
                }
            }
        }
        
        public InFrameLayerContext(FrameContext owner, ISerializableLayer layer, ILayerSerializationContext serializationContext)
        {
            m_Owner = owner;
            m_Layer = layer;
            m_SerializationContext = serializationContext;

            m_CachedContentRoot = GetContentRoot();
            m_CachedFrameContentFilePath = GetFrameContentFilePath();

            // TODO: Async creation here!
            Directory.CreateDirectory(ContentRoot);
            m_FileHandle = File.OpenHandle(m_CachedFrameContentFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);

            dbg_LogFilePath = m_CachedFrameContentFilePath + ".journal";
            // dbg_LogFile = File.CreateText(m_CachedFrameContentFilePath + ".journal");
        }

        internal void RegisterObjectChange(ISerializableObject fileSystemObject)
        {
            // This is non-sense, objects marked for deletion are deleted for good
            // m_DeletedObjects.Remove(fileSystemObject);
            m_UnserializedChangedObjects.Add(fileSystemObject);
        }

        /// <remarks>
        /// Sequential/single threaded -> safe without lock.
        /// </remarks>
        internal void Complete()
        {
            m_SerializationContext.Complete(ContentRoot);

            lock (m_Lock)
            {
                foreach (var fragment in m_Fragments)
                {
                    if (fragment.Value != null)
                    {
                        fragment.Value.Flush();
                    }
                }
            }
        }
        internal void RegisterObjectRemoval(ISerializableObject fileSystemObject)
        {
            m_UnserializedChangedObjects.Remove(fileSystemObject);
            m_DeletedObjects.Add(fileSystemObject.GetRemovalInfo());
        }

        public void SerializeDescriptors()
        {
            // Serialize valid objects
            while (true)
            {
                ISerializableObject target;

                lock (m_Lock)
                {
                    if (m_UnserializedChangedObjects.Any() == false)
                    {
                        break;
                    }

                    target = m_UnserializedChangedObjects.First();
                }

                ExpediteSerialization(target);
            }

            // Serialize deleted objects
            foreach (var deletedObject in m_DeletedObjects)
            {
                lock (m_Lock)
                {
                    SerializeRemovedObject(deletedObject);
                }
                
                // There's nobody up there to be notified, the object is assumed to be gone
                // deletedObject.NotifySerialized(m_Owner);
            }

            // TODO: Better placement!
            File.WriteAllText(GetIdFilePath(), ContentID);
        }

        internal Dictionary<FileBlockKey, FileBlockPlacement>.Enumerator GetBlockEnumerator()
        {
            return m_FileBlockData.GetEnumerator();
        }

        private string ContentID => m_Layer.Name;


        public void ExpediteSerialization(ISerializableObject childNode)
        {
            bool performingSerialization = false;
            ManualResetEventSlim? waitEvent = null;

            lock (m_Lock)
            {
                if (m_UnserializedChangedObjects.Contains(childNode) == false)
                {
                    return;
                }

                if (m_PendingSerializationChangedObjects.Add(childNode))
                {
                    performingSerialization = true;
                }
                else
                {
                    waitEvent = GetSerializationWaitEvent();
                }
            }

            if (performingSerialization)
            {
                //Serialize the thing
                // TODO: Lock handling here!!!
                // The lock should be fairly uncontested but it's not desirable to treat it like this anyway!!!
                lock (m_Lock)
                {
                    SerializeObject(childNode);
                }

                childNode.NotifySerialized(m_Owner);

                lock (m_Lock)
                {
                    m_UnserializedChangedObjects.Remove(childNode);
                    m_PendingSerializationChangedObjects.Remove(childNode);
                }

                m_SerializationWaitEvent?.Set();
            }
            else
            {
                while (true)
                {
                    waitEvent!.Wait(1);

                    lock (m_Lock)
                    {
                        if (m_UnserializedChangedObjects.Contains(childNode) == false)
                        {
                            return;
                        }
                    }

                    waitEvent.Reset();
                }
            }
        }

        private readonly object m_Lock = new();

        private ManualResetEventSlim? m_SerializationWaitEvent;

        private ManualResetEventSlim GetSerializationWaitEvent()
        {
            if (m_SerializationWaitEvent == null)
            {
                m_SerializationWaitEvent = new ManualResetEventSlim();
            }

            return m_SerializationWaitEvent;
        }

        private void SerializeObject(ISerializableObject childNode)
        {
            m_SerializationContext.SerializeObject(childNode);
        }
        private void SerializeRemovedObject(RemovedObjectInfo childNode)
        {
            m_SerializationContext.AddRemovedObject(childNode);
        }
        //internal void SerializeToStream(FileStream frameStream)
        //{
        //    m_SerializationContext.SerializeToStream(frameStream);
        //}

        private ulong m_NextBlockStreamEntryOffset = 0;

        /// <summary>
        /// Set of all blocks currently registered for serialization and neither dumped yet nor being dumped yet.
        /// </summary>
        private readonly HashSet<CacheBlock> m_PendingChangedContent2 = new();
        internal Dictionary<FileBlockKey, FileBlockPlacement> m_FileBlockData = new();
        private bool disposedValue;

        internal void RegisterContentChange(CacheBlock block, ISerializableObject targetObject)
        {
            lock (m_Lock)
            {
                // It's possible a block gets pushed here multiple times:
                // - Repeated registration on the block due to multiple writes to the block on the same file. It _can_ still be here, but could also got flushed already
                // - It got reused and re-serialized, in which case it _should not be here_ as it either had to get flushed or abandoned & unregistered...?

                // TODO: Do I need this check here at all?
                if (m_PendingChangedContent2.Contains(block))
                {
                    // Dirty block cannot be vacated without a flush which in turn means it would not be part of "pending" here anymore
                    // TODO: Sure?
                    return;
                }

                // TODO: unify the flush property!
                if ((block.Flushed == true) && (block.Flushed2 == true))
                {
                    // The block got flushed since the request chain started, no need to track it
                    return;
                }

                // It's possible a file segments gets pushed here multiple times. I only care about the last change. Previous changes can come either from the same cache block or from different cache block. If different block it should be dumped already (since it would not be different block otherwise), if so I can/should replace that content rather than going for new disk space.
                // This can very well happen - block can be flushed concurrently and here it can either be done or in progress (or not)
                // Debug.Assert(block.NeedsFlush, "Check whether this happens. AFAIK the code does not guarantee this would not happen");
                // The scenario here (^) is 
                // - block is loaded, dirty, in pending set
                // - block is written again and gets flushed before this call executes
                // - this call registers block without valid flush case

                //m_PendingChangedContent[block] = dumpInfo;
                m_PendingChangedContent2.Add(block);
            }
        }

        internal void UnregisterContentChange(CacheBlock block, ISerializableObject targetObject)
        {
            lock (m_Lock)
            {
                // This block does not need to be processed anymore.
                m_PendingChangedContent2.Remove(block);
            }
        }

        /// <summary>
        /// Ensures given block is serialized within the context if the context still tracks it as dirty.
        /// </summary>
        /// <remarks>
        /// Can only be called owning block's shared lock or higher.
        /// </remarks>
        internal bool WaitForBlockSerialization(CacheBlock cacheBlock)
        {
            // Since caller owns a read lock (or more) the block cannot "move" for the duration of this call - it corresponds to specific segment of specific "file". It only can be read from/written to over the course of this call. As such the only thing to consider here is "whether this block still needs to be serialized as part of this frame". 
            lock (m_Lock)
            {
                if ((m_PendingChangedContent2.Contains(cacheBlock) == false) && 
                    (m_PendingCacheBlockFlushes.ContainsKey(cacheBlock)) == false)
                {
                    // Neither queued nor pending
                    return true;
                }

                // Anyway, I need to flush/sync with pending flush now since the block is "known" here
            }

            return cacheBlock.Flush();
        }

        private ulong m_LastWriteHighwater = 0;

        private FileStorageFragment? GetFragmentForOffset(ulong fileId, ulong offset)
        {
            FileStorageFragment? fragment = FileBlockLocator.GetFragmentForOffset(offset);

            return fragment;

            // return new(fileId, fragment.Value.FragmentId);
        }

        public bool SerializeBlock(CacheBlock block, ISerializableObject fileNode)
        {
            ulong streamWriteOffset = 0;
            ulong writeHighWater = 0, currentHighWater, alignedWriteHighWater;

            FileBlockKey key = new(fileNode.ID, block.Offset);

            //Dbg_LogMessage($"[{DateTime.Now}] Serializing content '{key}'");

            FileStorageFragment? fragment = GetFragmentForOffset(fileNode.ID, block.Offset);
            // UInt128? fid = new(fileNode.ID, fragment.Value.FragmentId);
            FragmentHandleContext? fContext = null;
            bool shouldGoIntoFragment = false;
            FileBlockPlacement streamWritePlacement;

            lock (m_Lock)
            {
                // TODO: I should perhaps use "static" lookup unrelated to "pending" etc. ~ 
                bool pending = m_PendingCacheBlockFlushes.ContainsKey(block);

                Debug.Assert(pending == false);

                m_PendingChangedContent2.Remove(block);

                if (m_FileBlockData.TryGetValue(key, out streamWritePlacement))
                {
                    // This specific range of file content got processed already -- possibly even from the same cache block
                    streamWriteOffset = streamWritePlacement.Segment;
                    shouldGoIntoFragment = streamWritePlacement.Fragmented;

                    if (shouldGoIntoFragment)
                    {
                        // This has been marked as fragmented so I expect this the fragment to be valid, as well as the context
                        Debug.Assert(fragment != null);

                        // Figure out the fragment context!!
                        UInt128 fid = new(fileNode.ID, fragment.Value.FragmentId);

                        bool found = m_Fragments.TryGetValue(fid, out fContext);

                        Debug.Assert(found);
                        Debug.Assert(fContext != null);
                    }
                }
                else
                {
                    // Not being processed yet -> determine whether this should go into a fragment
                    if (fragment != null)
                    {
                        // Can go to fragment based on offset
                        UInt128 fid = new(fileNode.ID, fragment.Value.FragmentId);

                        if (m_Fragments.TryGetValue(fid, out fContext))
                        {
                            // Fragment viability determined already
                            Debug.Assert(fContext != null);
                            shouldGoIntoFragment = true;
                        }
                        else
                        {
                            // Else fragment not decided yet
                            // Use fragment move if this is the first block being written
                            // TODO: This should be tuned based on hit rate?
                            shouldGoIntoFragment = true;
                            m_Fragments[fid] = fContext = new FragmentHandleContext(fid);
                        }
                    }
                    // Else not going to fragment

                    if (shouldGoIntoFragment)
                    {
                        streamWritePlacement = new() { Segment = streamWriteOffset, Fragmented = true };
                    }
                    else
                    {
                        streamWriteOffset = m_NextBlockStreamEntryOffset++;
                        streamWritePlacement = new() { Segment = streamWriteOffset };
                    }

                    m_FileBlockData[key] = streamWritePlacement;
                }

                // TODO: Why do I push in the offset here?
#warning This is wrong, I need to use "more" info - e.g. for fragments
                m_PendingCacheBlockFlushes.Add(block, streamWriteOffset);

                writeHighWater = Math.Max(streamWriteOffset * CacheBlock.FixedSize + block.ValidBytes, m_NextBlockStreamEntryOffset * CacheBlock.FixedSize);
                currentHighWater = m_LastWriteHighwater;
            }

            //Dbg_LogMessage($"[{DateTime.Now}] Ensured content '{key}'");

            ulong mask = 0xfffffffffff00000;

            alignedWriteHighWater = (writeHighWater + 1024 * 1024 - 1) & mask;

            bool extendFile = (alignedWriteHighWater > currentHighWater);
            bool ioResult;

            if (shouldGoIntoFragment)
            {
                Debug.Assert(fContext != null);
                Debug.Assert(fragment != null);

                ioResult = WriteToFragmentFile(block, fragment.Value, fContext);
            }
            else
            {
                ioResult = WriteToStreamFile(block, streamWriteOffset, alignedWriteHighWater, extendFile);
            }

            lock (m_Lock)
            {
                m_PendingCacheBlockFlushes.Remove(block);

                if (ioResult == false)
                {
                    // Re-add the block for a retry
                    m_PendingChangedContent2.Add(block);

                    return false;
                }

                if (extendFile)
                {
                    if (m_LastWriteHighwater < alignedWriteHighWater)
                    {
                        m_LastWriteHighwater = alignedWriteHighWater;
                    }
                    // else race, legit
                }

                m_SerializationContext.AddBlock(fileNode, streamWritePlacement, block);
            }

            // This _should be_ useless here - the event should only be used for object metadata, not actual block content
            m_SerializationWaitEvent?.Set();

            return true;
        }

        private bool WriteToStreamFile(CacheBlock block, ulong streamWriteOffset, ulong alignedWriteHighWater, bool extendFile)
        {
            return WriteBlockToStream(block, streamWriteOffset, extendFile, alignedWriteHighWater);
        }

        enum MoveMethod:uint
        {
            Begin = 0,
            current = 1,
            End = 2
        }
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetEndOfFile(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFilePointerEx(IntPtr handle, long distance, out long newOffset, uint method);

        private ulong m_LastActualExtensionLength = 0;
        private readonly object m_StreamExtensionLock = new();

        private bool WriteBlockToStream(CacheBlock block, ulong info_FrameStreamBlockOffset, bool extendFile, ulong alignedWriteHighWater)
        {
            if (extendFile)
            {
                bool extended = false;

                lock (m_StreamExtensionLock)
                {
                    if (m_LastActualExtensionLength < alignedWriteHighWater)
                    {
                        // TODO try enabling this again
                        // I've seen corruption in the past where extending would not work well with concurrent writes. At the time the issue _may have been_ due to writes happening via other APIs as well, but I'm not sure at this point. Re-enabling this thus _might have consequences_.
                        //try
                        //{
                        //    RandomAccess.SetLength(m_FileHandle, (long) alignedWriteHighWater);
                        //}
                        //catch (Exception)
                        //{
                        //    Console.Error.WriteLine("huh?");
                        //}

                        m_LastActualExtensionLength = alignedWriteHighWater;
                        extended = true;
                    }
                    else
                    {
                        // Race, legit
                    }
                }

                if (extended)
                {
                    //this.m_Owner.Logger.LogInformation("Frame: extended file '{Path}' to {Length}", m_CachedFrameContentFilePath, alignedWriteHighWater);
                }
            }

            var span = block.Bytes.AsSpan(0, (int)block.ValidBytes);
            long localOffset = (long) info_FrameStreamBlockOffset * CacheBlock.FixedSize;

            try
            {
                RandomAccess.Write(m_FileHandle, span, localOffset);
            }
            catch (IOException ex)
            {
                // This may be expected ~ disk IO error, no space etc.
                m_Owner.Logger.LogError("Failed to write block to stream for frame {FrameID}: {Offset}+{Length} to handle {Handle}: {Error}", m_Owner.ID, localOffset, block.ValidBytes, m_FileHandle.ToString(), ex);

                return false;
            }
            catch (Exception ex)
            {
                m_Owner.Logger.LogCritical("Failed to write block to stream for frame {FrameID}: {Offset}+{Length} to handle {Handle}: {Error}", m_Owner.ID, localOffset, block.ValidBytes, m_FileHandle.ToString(), ex);

                Debug.Assert(false, $"Unexpected error when writing block: {ex}");

                return false;
            }

            //if (StorageHelpers.Dbg_CheckIsNonZero(span) == false)
            //{
            //    this.m_Owner.Logger.LogInformation("Frame: writing '{Bytes}' from offset '{Offset}' to file '{Path}': non-zero: {IsNonZero}", span.Length, (long)info_FrameStreamBlockOffset * CacheBlock.FixedSize, m_CachedFrameContentFilePath, StorageHelpers.Dbg_CheckIsNonZero(span));
            //}

            return true;
        }

        private readonly object m_HandleLock = new();

        private string GetContentRoot()
        {
            return  Path.Combine(m_Owner.GetFramePath(), Index.ToString());
        }
        private string GetFrameContentFilePath()
        {
            return Path.Combine(ContentRoot, "stream");
        }
        private string GetIdFilePath()
        {
            return Path.Combine(ContentRoot, "id");
        }

        private readonly string m_CachedFrameContentFilePath;
        private readonly string m_CachedContentRoot;

        public string FrameContentFilePath => m_CachedFrameContentFilePath;
        public string ContentRoot => m_CachedContentRoot;

        /// <summary>
        /// Set of currently pending flushes. Used to synchronize the flush with clients waiting for serialization of given block.
        /// </summary>
        private readonly Dictionary<CacheBlock, ulong> m_PendingCacheBlockFlushes = new();

        public int Index { get; init; }

        /// <summary>
        /// This is the final serialization.
        /// </summary>
        public bool SerializeCacheBlocks()
        {
            // TODO: Use linked list here instead, as secondary sequence perhaps.
            while (true)
            {
                if (FlushAllBlocks() == false)
                {
                    return false;
                }

                while (true)
                {
                    lock (m_Lock)
                    {
                        // TODO: From this and/or from the "being flushed"!! (or just wait for everything in "being flushed" afterwards)
                        if (m_PendingCacheBlockFlushes.Any() == false)
                        {
                            break;
                        }
                    }

                    Thread.Yield();
                }

                lock (m_Lock)
                {
                    // Exit the flush successfully if there's nothing more to be flushed
                    if ((m_PendingCacheBlockFlushes.Any() == false) && (m_PendingChangedContent2.Any() == false))
                    {
                        return true;
                    }
                }
            }
        }

        private bool FlushAllBlocks()
        {
            // TODO: This explicit list should not be necessary here - this method should only be relevant at the point where the context is "closing out", no more additions.
            List<CacheBlock> allBlocks;

            lock (m_Lock)
            {
                // TODO: From this and/or from the "being flushed"!! (or just wait for everything in "being flushed" afterwards)
                if (m_PendingChangedContent2.Count == 0)
                {
                    return true;
                }

                allBlocks = m_PendingChangedContent2.ToList();
            }

#warning TODO This whole piece is _very bad_
            bool lockFailures = false;
            int factualEnd = allBlocks.Count;

            while (factualEnd > 0)
            {
                int end = factualEnd;

                for (int index = 0; index < end;)
                {
                    CacheBlock? target = null;

                    lock (m_Lock)
                    {
                        CacheBlock? current = null;

                        while (index < end)
                        {
                            current = allBlocks[index];

                            if (current.Flushed || m_PendingChangedContent2.Contains(current) == false)
                            {
                                // Not there anymore, skip
                                m_PendingChangedContent2.Remove(current);

                                allBlocks[index] = allBlocks[end - 1];
                                end--;

                                current = null;
                            }
                            else
                            {
                                // Not true necessarilly
                                //Debug.Assert(current.NeedsFlush || current.FlushPending);

                                break;
                            }
                        }

                        if (current != null)
                        {
                            if (current.TryAcquireReadLock() == false)
                            {
                                // TODO This should be a list and I should be trying the next item instead
                                lockFailures = true;

                                continue;
                            }

                            target = current;
                            index++;
                        }
                    }

                    if (target == null)
                    {
                        Debug.Assert(index == end);

                        break;
                    }

                    try
                    {
                        if (object.ReferenceEquals(target.Context, this.m_Owner) == false)
                        {
                            // This is legit, the block can be registered here and reused before the flush here takes place.
                            allBlocks[index - 1] = allBlocks[end - 1];
                            end--;

                            lock (m_Lock)
                            {
                                m_PendingChangedContent2.Remove(target);
                            }
                        }
                        else
                        {
                            if (WaitForBlockSerialization(target) == false)
                            {
                                return false;
                            }
                        }
                    }
                    finally
                    {
                        target.ReleaseShareableLock();
                    }

                    // DBG!!!
                    lock (m_Lock)
                    {
#warning TODO: I hit this assert in-flight, the "WaitForBlockSerialization" needs to be enhanced to provide more information on what happened in Flush. I suspect later changes in block and a Flush elsewhere..?
                        // This probably is legit - block can be added even if flush is pending already
                        //Debug.Assert(m_PendingChangedContent.ContainsKey(target) == false);
                    }
                }

                factualEnd = end;
            }

            return true;
        }

        internal void AddContentInfo(Dictionary<FileBlockKey, FileBlockSourceContext> blocks)
        {
            foreach (var block in m_FileBlockData)
            {
                blocks[block.Key] = new(this, block.Value);
            }
        }

        internal bool ContainsContent(FileBlockKey key)
        {
            //Dbg_LogMessage($"[{DateTime.Now}] Querying content '{key}'");

            lock (m_Lock)
            {

#warning TODO: Lock
                bool result = m_FileBlockData.ContainsKey(key);

                //Dbg_LogMessage($"[{DateTime.Now}] Queried content '{key}': {result}");

                return result;
            }
        }

        internal bool ReadContent(FileBlockKey key, byte[] bytes, uint length, out uint bytesRead, out bool skipToBaseline)
        {
            FileBlockPlacement fileBlockPlacement;

            lock (m_Lock)
            {
                if (m_FileBlockData.TryGetValue(key, out fileBlockPlacement) == false)
                {
                    skipToBaseline = false;
                    bytesRead = 0;

                    return false;
                }
            }

            if (fileBlockPlacement.Fragmented)
            {
                return ReadBlockFromFragment(key, bytes, length, out bytesRead, out skipToBaseline);
            }
            else
            {
                skipToBaseline = false;

                return ReadContentAtOffset(bytes, 0, length, out bytesRead, fileBlockPlacement.Segment);
            }
        }

        internal bool ReadContentAtOffset(byte[] bytes, int bufferOffset, uint length, out uint bytesRead, ulong info_FrameStreamBlockOffset)
        {
            bool reset = false;

            bytesRead = 0;

            while (reset == false)
            {
                bytesRead = ReadBlockFromStream(bytes, bufferOffset, (int)length, (long)info_FrameStreamBlockOffset * CacheBlock.FixedSize, out bool corrupted);

                if (corrupted == false)
                {
                    break;
                }

                // TODO: This needs to be thread-safe
                m_FileHandle.Dispose();
                m_FileHandle = File.OpenHandle(m_CachedFrameContentFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);

                reset = true;

                bytesRead = ReadBlockFromStream(bytes, bufferOffset, (int)length, (long)info_FrameStreamBlockOffset * CacheBlock.FixedSize, out corrupted);

                // TODO handle result
            }

            return true;
        }

        private uint ReadBlockFromStream(byte[] bytes, int bufferOffset, int length, long offset, out bool corrupted)
        {
            // TODO: Use this
            corrupted = false;

            var span = bytes.AsSpan(bufferOffset, length);
            uint result = (uint) RandomAccess.Read(m_FileHandle, span, offset);

            if (StorageHelpers.Dbg_CheckIsNonZero(span) == false)
            {
                //this.m_Owner.Logger.LogInformation("Frame: read '{Bytes}' from offset '{Offset}' in file '{Path}': non-zero: {IsNonZero} (result: {result})", span.Length, offset, m_CachedFrameContentFilePath, StorageHelpers.Dbg_CheckIsNonZero(span), result);
            }

            return result;
        }

        internal void Init()
        {
            Directory.CreateDirectory(ContentRoot);
        }

        /// <remarks>
        /// Sequential/single threaded -> safe without lock.
        /// </remarks>
        internal void AddContent(ILayerMergeContext layerMergeContext)
        {
            m_SerializationContext.AddContent(layerMergeContext);
        }
        /// <remarks>
        /// Sequential/single threaded -> safe without lock.
        /// </remarks>
        internal void AddContent(ILayerLoadContext layerMergeContext)
        {
            m_SerializationContext.AddContent(layerMergeContext);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                    m_FileHandle.Dispose();

                    lock (m_Lock)
                    {
                        foreach (var fragment in m_Fragments)
                        {
                            fragment.Value.Dispose();
                        }

                        m_Fragments.Clear();
                    }
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~InFrameLayerContext()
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

        private string GetFragmentFilePath(UInt128 identifier)
        {
            return Path.Combine(ContentRoot, identifier.ToString("x"));
        }

        /// <summary>
        /// Attempts to move the fragment in question from context to stable store.
        /// </summary>
        /// <param name="contentKey">Content object the fragment pertains to.</param>
        /// <param name="fragmentId">ID of the fragment to be moved.</param>
        /// <param name="blockStore">Target store.</param>
        /// <returns>Move result (success, failure, absence).</returns>
        internal FragmentMoveResult MoveFragment(IoRequestContext context, ulong contentKey, ulong fragmentId, ILocalStore blockStore)
        {
            // Is the fragment opened here?
            //  If so was it moved?
            //    If so exit
            //    Else move it based on the handle
            // If not can it be opened?
            //  If so open it and move it
            //  Else exit

            UInt128 identifier = new(contentKey, fragmentId);
            FragmentHandleContext? handleContext = null;
            FragmentHandleContext.TryInitResult tryInitializeHandle;

            try
            {
                lock (m_Lock)
                {
                    if (m_Fragments.TryGetValue(identifier, out handleContext) == false)
                    {
                        m_Fragments[identifier] = handleContext = new(identifier);
                    }

                    if (handleContext == null)
                    {
                        m_Owner.Logger.LogError("Could not move content fragment ({Id}): handle context is undefined", identifier.ToString("x"));

                        return FragmentMoveResult.Failed;
                    }

                    tryInitializeHandle = handleContext.TryBeginInitializingHandle();
                    handleContext.AddRef();
                }

                if (tryInitializeHandle == FragmentHandleContext.TryInitResult.Initialize)
                {
                    bool initAttemptResult = handleContext.TryInitializeHandle(GetFragmentFilePath(identifier), false);

                    if (initAttemptResult == false)
                    {
                        m_Owner.Logger.LogError("Could not init handle for object {Object}", identifier);

                        return FragmentMoveResult.Failed;
                    }
                }
                else if (tryInitializeHandle == FragmentHandleContext.TryInitResult.WaitForInitialize)
                {
                    handleContext.WaitForHandle();
                }

                if (handleContext.IsValid() == false)
                {
                    m_Owner.Logger.LogWarning("MoveFragment: could not find fragment {Object} (handle is invalid). Moved already?", identifier.ToString("x"));

                    return FragmentMoveResult.NotFound;
                }

                m_Owner.Logger.LogTrace("Moving fragment {ID} by handle from frame '{Source}' to base", handleContext.ID.ToString("x"), this.m_Owner.ID);

                return handleContext.TryMoveViaHandle(context, blockStore, m_Owner.Logger);
            }
            catch (Exception error)
            {
                m_Owner.Logger.LogWarning("Could not move? fragment {Object}: {Error}", identifier.ToString("x"), error);
            }
            finally
            {
                handleContext?.ReleaseRef();
            }

            return FragmentMoveResult.Failed;
        }

        private bool ReadBlockFromFragment(FileBlockKey key, byte[] bytes, uint length, out uint bytesRead, out bool skipToBaseline)
        {
            bytesRead = 0;
            skipToBaseline = false;

            FileStorageFragment? fragment = GetFragmentForOffset(key.FileID, key.BlockOffset);
            // UInt128? fid = new(fileNode.ID, fragment.Value.FragmentId);
            // FragmentHandleContext? fContext = null;
            // bool shouldGoIntoFragment = false;
            // FileBlockPlacement streamWritePlacement;

            if (fragment == null)
            {
                Debug.Assert(false, "Unexpected");

                return false;
            }

            //lock (m_Lock)
            //{
            //    if (m_FileBlockData.TryGetValue(key, out streamWritePlacement) == false)
            //    {
            //        Debug.Assert(false, "Unexpected");

            //        return false;
            //    }
            //}

            UInt128 identifier = new(key.FileID, fragment.Value.FragmentId);
            FragmentHandleContext? handleContext = null;
            FragmentHandleContext.TryInitResult tryInitializeHandle;

            try
            {
                lock (m_Lock)
                {
                    if (m_Fragments.TryGetValue(identifier, out handleContext) == false)
                    {
                        m_Fragments[identifier] = handleContext = new(identifier);
                    }

                    if (handleContext == null)
                    {
                        // skipToBaseline
                        return false;
                    }

                    tryInitializeHandle = handleContext.TryBeginInitializingHandle();
                    handleContext.AddRef();
                }

                if (tryInitializeHandle == FragmentHandleContext.TryInitResult.Initialize)
                {
                    bool initAttemptResult = handleContext.TryInitializeHandle(GetFragmentFilePath(identifier), false);

                    if (initAttemptResult == false)
                    {
                        m_Owner.Logger.LogError("Could not init handle for object {Object}", identifier);

                        return false;
                    }
                }
                else if (tryInitializeHandle == FragmentHandleContext.TryInitResult.WaitForInitialize)
                {
                    handleContext.WaitForHandle();
                }

                if (handleContext.IsValid() == false)
                {
                    skipToBaseline = true;

                    m_Owner.Logger.LogWarning("Read (frame): Could not find fragment {Object} (handle is invalid). Moved?", identifier.ToString("x"));

                    return false;
                }

                return handleContext.ReadBlock(fragment.Value, key, bytes, length, out bytesRead);
            }
            catch (Exception error)
            {
                m_Owner.Logger.LogWarning("Could not read? fragment {Object}: {Error}. Location: {Stack}. Disposing: {Disposing} Disposal stack: {DisposalStack}", identifier.ToString("x"), error, Environment.StackTrace, handleContext?.m_DbgDisposalInitiated, handleContext?.m_DbgDisposalStack);
            }
            finally
            {
                handleContext?.ReleaseRef();
            }

            return false;
        }

        private bool WriteToFragmentFile(CacheBlock block, FileStorageFragment fragment, FragmentHandleContext handleContext)
        {
            // TODO: Not considering refs as this method is expected to be executed during frame's pending state where the context _cannot_ be deleted?
            FragmentHandleContext.TryInitResult tryInitializeHandle = handleContext.TryBeginInitializingHandle();

            if (tryInitializeHandle == FragmentHandleContext.TryInitResult.Initialize)
            {
                bool initAttemptResult = handleContext.TryInitializeHandle(GetFragmentFilePath(handleContext.ID), true);

                if (initAttemptResult == false)
                {
                    m_Owner.Logger.LogError("Could not init handle for object {Object}", handleContext.ID);

                    return false;
                }
            }
            else if (tryInitializeHandle == FragmentHandleContext.TryInitResult.WaitForInitialize)
            {
                handleContext.WaitForHandle();
            }

            if (handleContext.IsValid() == false)
            {
                m_Owner.Logger.LogError("Write (frame): could not find fragment {Object} (handle is invalid).", handleContext.ID.ToString("x"));

                return false;
            }

            // Now do the actual IO
            return handleContext.WriteBlock(block, fragment, m_Owner.Logger);
        }

        private readonly Dictionary<UInt128, FragmentHandleContext> m_Fragments = new();

        class FragmentHandleContext: IDisposable
        {
            public enum InternalState
            {
                New,
                HandleInitPending,
                HandleInitFailed,
                HandleResolved,
                HandleResolved_NoFile,
                Terminating // TODO?
            };

            private long m_RefCount;
            private SafeFileHandle m_FileHandle;
            private string? m_SourcePath;
            private ManualResetEventSlim m_InitEvent = new(false);
            private UInt128 m_Identifier;

            private InternalState m_State = InternalState.New;
            private bool disposedValue;

            public UInt128 ID => m_Identifier;

            public FragmentHandleContext(UInt128 identifier)
            {
                this.m_Identifier = identifier;
            }

            public enum TryInitResult
            {
                Initialize,
                WaitForInitialize,
                Skip
            }

            public TryInitResult TryBeginInitializingHandle()
            {
                lock (this)
                {
                    if (m_State == InternalState.HandleInitPending)
                    {
                        return TryInitResult.WaitForInitialize;
                    }

                    if ((m_State == InternalState.New) || (m_State == InternalState.HandleInitFailed))
                    {
                        m_State = InternalState.HandleInitPending;

                        return TryInitResult.Initialize;
                    }

                    return TryInitResult.Skip;
                }
            }

            internal void AddRef()
            {
                Interlocked.Increment(ref m_RefCount);
            }

            internal void ReleaseRef()
            {
                Interlocked.Decrement(ref m_RefCount);
            }

            internal bool IsValid()
            {
                return (m_FileHandle.IsInvalid == false);
            }

            // TODO: Clean this up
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

            internal bool TryInitializeHandle(string path, bool creating)
            {
                try
                {
                    // TODO: I should be sparse-allocating for the full fragment size here
                    IntPtr existingFileHandle;
                    SafeFileHandle? sfh = null;

                    if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                    {
                        existingFileHandle = NativeMethods.CreateFile(path, NativeMethods.EFileAccess.GenericRead | NativeMethods.EFileAccess.GenericWrite | NativeMethods.EFileAccess.Delete, NativeMethods.EFileShare.Read | NativeMethods.EFileShare.Write | NativeMethods.EFileShare.Delete, IntPtr.Zero, creating ? NativeMethods.ECreationDisposition.OpenAlways : NativeMethods.ECreationDisposition.OpenExisting, NativeMethods.EFileAttributes.Normal, IntPtr.Zero);
                    }
                    else
                    {
                        // TODO: Clean this up
                        sfh = File.OpenHandle(Platform_CanonicalizePath(path), creating ? FileMode.OpenOrCreate : FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, FileOptions.None);
                        existingFileHandle = sfh.DangerousGetHandle();
                    }

                    bool invalid = (existingFileHandle.ToInt64() == 0) || (existingFileHandle.ToInt64() == -1);
                    int lastError = Marshal.GetLastWin32Error();

                    // logger.LogTrace("Opening storage object fragment {Object}: invalid: {Invalid}: last error: {Error}: creating: {CreateFlag}. Handle is {Handle}, TID {TID}, UID {UID}", path, invalid, lastError, creating, existingFileHandle, Environment.CurrentManagedThreadId, m_UID);

                    if ((existingFileHandle.ToInt64() == 0) || (existingFileHandle.ToInt64() == -1))
                    {
                        // TODO: Invalid?
                        m_FileHandle = new SafeFileHandle();

                        int fullFileOpenError = Marshal.GetLastWin32Error();

                        if (fullFileOpenError == 2 || fullFileOpenError == 3)
                        {
                            lock (this)
                            {
                                m_State = InternalState.HandleResolved_NoFile;
                            }

                            return true;
                        }
                        else
                        {
                            lock (this)
                            {
                                m_State = InternalState.HandleInitFailed;
                            }

                            return false;
                        }
                    }

                    m_FileHandle = sfh ?? new SafeFileHandle(existingFileHandle, true);
                    m_SourcePath = path;

                    lock (this)
                    {
                        m_State = InternalState.HandleResolved;
                    }

                    return true;
                }
                catch (FileNotFoundException)
                {
                    // TODO: Invalid?
                    m_FileHandle = new SafeFileHandle();

                    lock (this)
                    {
                        m_State = InternalState.HandleResolved_NoFile;
                    }

                    return true;
                }
                catch (DirectoryNotFoundException)
                {
                    // TODO: Invalid?
                    m_FileHandle = new SafeFileHandle();

                    lock (this)
                    {
                        m_State = InternalState.HandleResolved_NoFile;
                    }

                    return true;
                }
                catch (Exception)
                {
                    // TODO: Invalid?
                    m_FileHandle = new SafeFileHandle();

                    lock (this)
                    {
                        m_State = InternalState.HandleInitFailed;
                    }

                    return false;
                }
                finally
                {
                    m_InitEvent.Set();
                }
            }

            internal FragmentMoveResult TryMoveViaHandle(IoRequestContext context, ILocalStore blockStore, ILogger logger)
            {
                // TODO: Safe to read per preceding calls? Dubious design...
                SafeFileHandle handle = m_FileHandle;

                // Assert on handle..
// #error TODO: Let store know any handle to the fragment file in there needs to be dropped

                // TODO: Nullability proper
                return blockStore.MoveFragmentByHandle(context, handle, this.ID, m_SourcePath!);
            }

            internal void WaitForHandle()
            {
                m_InitEvent.Wait();
            }

            internal bool WriteBlock(CacheBlock block, FileStorageFragment fragment, ILogger logger)
            {
                // TODO: Fragment should be part of the context definition...
                var span = block.Bytes.AsSpan(0, (int)block.ValidBytes);

                Debug.Assert(block.Offset >= fragment.StartOffset);
                Debug.Assert(block.Offset + CacheBlock.FixedSize <= fragment.EndOffset);

                ulong localOffset = block.Offset - fragment.StartOffset;

                try
                {
                    RandomAccess.Write(m_FileHandle, span, (long) localOffset);
                }
                catch (IOException ex)
                {
                    // This may be expected ~ disk IO error, no space etc.
                    logger.LogError("Failed to write the block for {FragmentID}: {Offset}+{Length} to handle {Handle}: {Error}", fragment.FragmentId, fragment.StartOffset, fragment.Length, m_FileHandle.ToString(), ex);

                    return false;
                }
                catch (Exception ex)
                {
                    logger.LogCritical("Failed to write the block for {FragmentID}: {Offset}+{Length} to handle {Handle}: {Error}", fragment.FragmentId, fragment.StartOffset, fragment.Length, m_FileHandle.ToString(), ex);

                    Debug.Assert(false, $"Unexpected error when writing block: {ex}");

                    return false;
                }

                return true;
            }

            internal bool ReadBlock(FileStorageFragment fragment, FileBlockKey block, byte[] bytes, uint length, out uint bytesRead)
            {
                // TODO: Fragment should be part of the context definition...
                var span = bytes.AsSpan(0, (int) length);

                Debug.Assert(block.BlockOffset >= fragment.StartOffset);
                Debug.Assert(block.BlockOffset + CacheBlock.FixedSize <= fragment.EndOffset);

                ulong localOffset = block.BlockOffset - fragment.StartOffset;

                // TODO: Error handling
                bytesRead = (uint) RandomAccess.Read(m_FileHandle, span, (long)localOffset);

                return true;
            }

            internal bool m_DbgDisposalInitiated = true;
            internal string m_DbgDisposalStack = string.Empty;

            protected virtual void Dispose(bool disposing)
            {
                if (!disposedValue)
                {
                    if (disposing)
                    {
                        // TODO: dispose managed state (managed objects)
                        m_DbgDisposalInitiated = true;

                        m_FileHandle.Dispose();
                        m_InitEvent.Dispose();

                        // m_DbgDisposalStack = Environment.StackTrace;
                    }

                    // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                    // TODO: set large fields to null
                    disposedValue = true;
                }
            }

            public void Dispose()
            {
                // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
                Dispose(disposing: true);
                GC.SuppressFinalize(this);
            }

            internal void Flush()
            {
                if (IsValid())
                {
                    if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                    {
                        NativeMethods.FlushFileBuffers(m_FileHandle.DangerousGetHandle());
                    }
                    else
                    {
                        // TODO: Not supported on other platforms at the moment (!)??
                        int res = NativeMethodsLx.fsync((int) m_FileHandle.DangerousGetHandle());
                    }
                }
            }
        }
    }

    public struct FileBlockPlacement
    {
        /// <summary>
        /// Logical (cache block units) offset to write the block to.
        /// </summary>
        public ulong Segment { get; set; }

        /// <summary>
        /// If set, the block is placed in a fragment driven by logical offset of the block.
        /// </summary>
        /// <remarks>
        /// Fragment schema is fixed and depends solely on file offsets - like, 0-1 MB = shared stream, 1-40 MB = 1 MB blocks, 40-400 MB = 10 MB blocks, 400-4000 MB = 100 MB blocks etc.
        /// </remarks>
        public bool Fragmented { get; set; }
    }
}
