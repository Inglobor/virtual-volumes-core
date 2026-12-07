using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Linq.Expressions;

namespace WW.VV.Core.Stores
{
    public interface IIoOpContext
    {
        FrameContext FrameContext { get; }
        void Release(IoRequestContext ioRequestContext);
    }

    public class FrameContext : IDisposable
    {
        private StorageManager m_StorageManager;

        public ILogger Logger => m_StorageManager.Logger;


        public FrameContext(StorageManager storageManager, ulong id)
        {
            ID = id;
            m_StorageManager = storageManager;

            // TODO: This needs to happen outside construction/lock/.. to prevent stalls
            Directory.CreateDirectory(Path.Combine(m_StorageManager.FrameContentRoot, ID.ToString()));
        }

        public bool IsDirty
        {
            get
            {
                lock (m_Lock)
                {
                    return m_Status.HasFlag(InternalStatus.Dirty);
                }
            }
        }

        public ulong ID { get; init; }

        private readonly object m_Lock = new();
        private InternalStatus m_Status;

        private bool StatusIsClosed => ((m_Status & InternalStatus.Closed) == InternalStatus.Closed);


        internal void Close()
        {
            lock (m_Lock)
            {
                m_Status |= InternalStatus.Closed;
            }
        }

        [Flags]
        enum InternalStatus
        {
            None = 0,
            /// <summary>
            /// Frame is not used for new IO anymore.
            /// </summary>
            Closed = 1,
            Dirty = 2,
            Applied = 4,
            Avoided = 8
        }

        public bool Complete()
        {
            Logger.LogTrace("Completing frame '{Frame}'", ID);

            try
            {
                if (CompleteInternal())
                {
                    Logger.LogTrace("Completed frame '{Frame}'", ID);

                    return true;
                }
                else
                {
                    Logger.LogError("Failed to complete frame '{Frame}'", ID);

                    return false;
                }
            }
            catch (Exception ex)
            {
                Logger.LogCritical("Failed to complete frame '{Frame}': {Ex}", ID, ex);

                return false;
            }
        }
        private bool CompleteInternal()
        {
            WaitForPendingIO();

            SerializeDescriptors();
            //TODO: Serialize descriptors for changed & removed objects

            // Serialize cache blocks to the stream
            if (SerializeCacheBlocks() == false)
            {
                Logger.LogError("Failed to serialize cache blocks for frame '{Frame}'", ID);

                return false;
            }

            Directory.CreateDirectory(GetFramePath());

#warning TODO: Use iteration-based names and store layer info in status file!

            foreach (var layerContext in m_Layers)
            {
                layerContext.Value.Complete();
            }

            File.WriteAllText(GetFrameStatusFilePath(), "Finalized");

            return true;
        }

        internal IEnumerator<InFrameLayerContext> GetContextEnumerator()
        {
            return m_Layers.Values.GetEnumerator();
        }

        internal static FrameContext Load(StorageManager storageManager, Dictionary<string, ISerializableLayer> m_ContentLayers, string frameContentRoot, ulong frameID)
        {
            string manifestRootPath = Path.Combine(frameContentRoot, frameID.ToString());

            FrameContext frame = new(storageManager, frameID);

            if (Directory.Exists(manifestRootPath))
            {
                foreach (var name in Directory.GetDirectories(manifestRootPath))
                {
                    string layerIDFilePath = Path.Combine(name, "id");
                    string layerID = File.ReadAllText(layerIDFilePath);

                    ILayerSerializationContext layerCtx = m_ContentLayers[layerID].CreateSerializationContext();

                    var iflc = frame.m_Layers[m_ContentLayers[layerID]] = new InFrameLayerContext(frame, m_ContentLayers[layerID], layerCtx);

                    layerCtx.LoadFrom(name);
                    iflc.m_FileBlockData = layerCtx.GetFileBlockData();
                }
            }

            frame.m_Status = InternalStatus.Closed;

            return frame;
        }

        private void SerializeDescriptors()
        {
            m_Layers.Values.FirstOrDefault()?.SerializeDescriptors();
        }

        public IoOpContext BeginIO(IoRequestContext ioRequestContext)
        {
            IoOpContext context = ioRequestContext.AcquireCachedIoOpContext();

            context.Bind(this);

            lock (m_Lock)
            {
                if (StatusIsClosed)
                {
                    System.Diagnostics.Debug.Assert(false);

                    throw new InvalidOperationException();
                }

#if DEBUG_LEVEL_0
                m_DbgPendingContexts.Add(context);
#endif

                m_PendingContentCount++;

                return context;
            }
        }
        public void EndIO(IoRequestContext ioRequestContext, IoOpContext context)
        {
            ManualResetEventSlim? syncObject = null;

            lock (m_Lock)
            {
#if DEBUG_LEVEL_0
                bool removed = m_DbgPendingContexts.Remove(context);

                System.Diagnostics.Debug.Assert(removed);
#endif

                m_PendingContentCount--;

                if ((m_PendingContentCount == 0) && StatusIsClosed)
                {
                    syncObject = m_IoCompletionSyncEvent;
                }
            }

            syncObject?.Set();

            context.Unbind(this);
            ioRequestContext.ReleaseCachedIoOpContext(context);
        }

        public void WaitForPendingIO()
        {
            ManualResetEventSlim syncEvent;

            lock (m_Lock)
            {
                System.Diagnostics.Debug.Assert(StatusIsClosed);

                if (m_PendingContentCount == 0)
                {
                    return;
                }

                if (m_IoCompletionSyncEvent == null)
                {
                    m_IoCompletionSyncEvent = new ManualResetEventSlim();
                }

                syncEvent = m_IoCompletionSyncEvent;
            }

            syncEvent.Wait();
        }

#if DEBUG_LEVEL_0
        private readonly HashSet<IoOpContext> m_DbgPendingContexts = new();
#endif

        private uint m_PendingContentCount;
        private ManualResetEventSlim? m_IoCompletionSyncEvent;

        public sealed class IoOpContext: IIoOpContext
        {
            internal IoOpContext()
            {
                //FrameContext = frameContext;
            }
            public IoOpContext(FrameContext frameContext)
            {
                FrameContext = frameContext;
            }

            public FrameContext FrameContext { get; private set; }

            internal void Bind(FrameContext frameContext)
            {
                Debug.Assert(FrameContext == null);

                FrameContext = frameContext;
            }

            public void Release(IoRequestContext ioRequestContext)
            {
                FrameContext.EndIO(ioRequestContext, this);
            }
            internal void Unbind(FrameContext frameContext)
            {
                Debug.Assert(object.ReferenceEquals(FrameContext, frameContext));

                FrameContext = null;
            }
        }

        // TODO: Should I? perhaps make this using interface or such instead, to facilitate serialization from other layers...

        private readonly Dictionary<ISerializableLayer, InFrameLayerContext> m_Layers = new();

        public void RegisterObjectChange(ISerializableObject fileSystemObject)
        {
            lock (m_Lock)
            {
                // TODO: Clarify thread safety etc.
                m_Status |= InternalStatus.Dirty;

                InFrameLayerContext context = GetLayerFrameContext(fileSystemObject.Layer);

                context.RegisterObjectChange(fileSystemObject);
            }
        }

        private InFrameLayerContext GetLayerFrameContext(ISerializableLayer layer)
        {
            if (m_Layers.TryGetValue(layer, out InFrameLayerContext? context) == false)
            {
                context = m_Layers[layer] = new InFrameLayerContext(this, layer, layer.CreateSerializationContext()) { Index = m_Layers.Count };

                context.Init();
            }

            return context;
        }

        public void RegisterObjectRemoval(ISerializableObject fileSystemObject)
        {
            lock (m_Lock)
            {
                m_Status |= InternalStatus.Dirty;

                InFrameLayerContext context = GetLayerFrameContext(fileSystemObject.Layer);

                context.RegisterObjectRemoval(fileSystemObject);
            }
        }
        public void RegisterContentChange(CacheBlock block, ulong accessorID, ISerializableObject targetObject)
        {
            InFrameLayerContext context;

            lock (m_Lock)
            {
                m_Status |= InternalStatus.Dirty;
                context = GetLayerFrameContext(targetObject.Layer);
            }

            context.RegisterContentChange(block, targetObject);
        }
        public void UnregisterContentChange(CacheBlock block, ulong accessorID, ISerializableObject targetObject)
        {
            InFrameLayerContext context;

            lock (m_Lock)
            {
                m_Status |= InternalStatus.Dirty;
                context = GetLayerFrameContext(targetObject.Layer);
            }

            context.UnregisterContentChange(block, targetObject);
        }
        // TODO.. really?
        public void ExpediteSerialization(ISerializableObject node)
        {
            m_Layers[node.Layer].ExpediteSerialization(node);
        }

        /// <summary>
        /// Ensures given block is serialized within the frame if the frame still tracks it as dirty.
        /// </summary>
        /// <remarks>
        /// Can only be called owning block's shared lock or higher.
        /// </remarks>
        internal bool WaitForBlockSerialization(CacheBlock cacheBlock)
        {
            InFrameLayerContext context;

            lock (m_Lock)
            {
                context = GetLayerFrameContext(cacheBlock.Owner.AsSerializable.Layer);
            }

            return context.WaitForBlockSerialization(cacheBlock);
        }

        public bool SerializeBlock(CacheBlock block, ISerializableObject fileNode)
        {
            InFrameLayerContext context;

            lock (m_Lock)
            {
                context = GetLayerFrameContext(block.Owner.AsSerializable.Layer);
            }

            return context.SerializeBlock(block, fileNode);
        }

        private bool SerializeCacheBlocks()
        {
            // Serialize all cache blocks. At this point every pending operation is finished -> I just need to flush every entry in the list
            foreach (var ctx in m_Layers)
            {
                if (ctx.Value.SerializeCacheBlocks() == false)
                {
                    Logger.LogError("Failed to serialize cache blocks for layer {Layer} in context of frame {Frame}", ctx.Key.Name, ID);

                    return false;
                }
            }

            return true;
        }

        public string GetFramePath()
        {
            return Path.Combine(m_StorageManager.FrameContentRoot, ID.ToString());
        }
        private string GetFrameStatusFilePath()
        {
            return Path.Combine(GetFramePath(), "status");
        }

        public static string GetStatusFilePath(string root, ulong frameID)
        {
            return Path.Combine(root, frameID.ToString(), "status");
        }

        internal bool ContainsContent(ISerializableLayer layer, FileBlockKey key)
        {
            InFrameLayerContext context;

            lock (m_Lock)
            {
                if (m_Layers.TryGetValue(layer, out context) == false)
                {
                    return false;
                }
            }

            return context.ContainsContent(key);
        }

        internal bool ReadContent(ISerializableLayer layer, FileBlockKey key, byte[] bytes, uint length, out uint bytesRead)
        {
            InFrameLayerContext context;

            lock (m_Lock)
            {
                if (m_Layers.TryGetValue(layer, out context) == false)
                {
                    bytesRead = 0;

                    return false;
                }
            }

            bool result =  context.ReadContent(key, bytes, length, out bytesRead, out bool skipToBaseline);

            if (skipToBaseline)
            {
                return false;
            }

            return result;
        }

        private long m_UsageRefCount;

        internal void AddUsageRef()
        {
            Interlocked.Increment(ref m_UsageRefCount);
        }
        internal void RemoveUsageRef()
        {
            Interlocked.Decrement(ref m_UsageRefCount);
        }
        internal bool HasUsageRef()
        {
            return (Interlocked.Read(ref m_UsageRefCount) != 0);
        }

        internal void Invalidate()
        {
            File.Delete(GetFrameStatusFilePath());

            lock (m_Lock)
            {
                m_Status |= InternalStatus.Applied;
            }
        }

        public void Dispose()
        {
            Debug.Assert(StatusIsClosed);

            foreach (var layer in m_Layers)
            {
                layer.Value.Dispose();
            }
        }

        internal void AddContentInfo(Dictionary<FileBlockKey, FileBlockSourceContext> blocks)
        {
            foreach (var context in m_Layers)
            {
                context.Value.AddContentInfo(blocks);
            }
        }
        internal void AddContentInfos(Dictionary<string, ILayerMergeContext> contexts)
        {
            foreach (var layer in m_Layers)
            {
                layer.Value.AddContent(contexts[layer.Key.Name]);
            }
        }
        internal void AddContentInfos(Dictionary<string, ILayerLoadContext> contexts)
        {
            foreach (var layer in m_Layers)
            {
                layer.Value.AddContent(contexts[layer.Key.Name]);
            }
        }
    }
}
