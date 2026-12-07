using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

using WW.VV.Adapters.Common;
using WW.VV.Common;
using WW.VV.Common.Components;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Core.APIs;
using WW.VV.Core.Components;
using WW.VV.Core.Stores;

namespace WW.VV.Core
{
    /// <summary>
    /// Represents the virtual volume itself, and its lifetime.
    /// </summary>
    public partial class Volume : IDisposable, IVolume, IAdapterVolume
    {
        /// <summary>
        /// Root IDO of the volume.
        /// </summary>
        private InfrastructureDirectoryObject m_Root;

        public IObjectNameProvider ObjectNameProvider { get; init; }

        private List<LayerBase> m_Layers;
        private WW.VV.Common.Configuration.Volume m_InitialConfiguration;

        private readonly DateTime m_CreationTime = DateTime.UtcNow;
        private uint m_NextLayerID = 1;

        public DateTime CreationTime => m_CreationTime;

        private ILogger m_Logger;

        public IoStatsManager IoStats { get; init; } = new IoStatsManager();

        private readonly List<IVolumeComponent> m_Components = new();
        private readonly Dictionary<Type, Func<Volume, IVolumeComponent>> m_ComponentRegistrations = new();

        public static Volume CreateVolume(WW.VV.Common.Configuration.Volume configuration, IObjectNameProvider? objectNameProvider = null, Cache? cache = null, ILocalStore? store = null, ILogger? logger = null)
        {
            return new Volume(configuration, objectNameProvider ?? ObjectNameProviderFactory.GetObjectNameProvider(),
                cache ?? new Cache(new WW.VV.Common.Configuration.Cache(), logger ?? NullLogger.Instance), store, logger);
        }
        public Volume(WW.VV.Common.Configuration.Volume configuration, IObjectNameProvider objectNameProvider, Cache cache, ILocalStore? store = null, ILogger? logger = null)
        {
            m_Logger = logger ?? NullLogger.Instance;

#warning TODO Need to clarify what happens in here and what happens during "init"
            m_InitialConfiguration = configuration;
            m_NextLayerID = Math.Max(1, configuration.Layers.Max(l => l.ID.GetValueOrDefault()));

            ObjectNameProvider = objectNameProvider;

            Cache = cache;
            BlockStore = store;

#warning TODO nasty hacks here, supersede the interim store logic completely
            Storage = new StorageManager((store as OnDemandStore).RootPath, configuration.Store, logger: logger);

            Storage.Initialize(this);

            m_BackgroundTicker = new BackgroundTicker(this);
        }

        private readonly BackgroundTicker m_BackgroundTicker;

        class LayerCreationContext
        {
            public WW.VV.Common.Configuration.LayerBase Configuration { get; init; }

            public CanonicObjectPath? Path { get; init; }

            public LayerBase Layer { get; private set; }
            public LayerCreationContext(Volume volume, WW.VV.Common.Configuration.LayerBase layerConfiguration)
            {
                this.Configuration = layerConfiguration;

                Path = CanonicObjectPath.CreatePath(volume.ObjectNameProvider, layerConfiguration.LogicalPath);
            }

            internal void CreateLayer(ILayerBuilder layerFactory, Volume volume, uint order)
            {
                Layer = volume.CreateLayer(layerFactory, Configuration, order);
            }
        }

        public void SanitizeNextObjectID(ulong maxID)
        {
            if (m_NextObjectID <= maxID)
            {
                m_NextObjectID = maxID + 1;
            }
        }

        public void Initialize(WW.VV.Common.Configuration.Volume configuration, ILayerBuilder layerFactory)
        {
            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            m_InitialConfiguration = configuration.Clone();
            m_Root = new InfrastructureDirectoryObject(this, null);

            var contexts = m_InitialConfiguration.Layers.Select(layer => new LayerCreationContext(this, layer)).ToList();

            // Ensure IDO structure is fully defined for layer insertion
            uint order = 0;

            foreach (var layerContext in contexts)
            {
                m_Root.EnsurePath(layerContext.Path);

                // TODO: Not like this, there should be some 'service provider' or such, for DI etc.
                try
                {
                    layerContext.CreateLayer(layerFactory, this, order);
                }
                catch (Exception error)
                {
                    m_Logger.LogError("Failed to create layer '{Layer}': {Error}", layerContext.Configuration.Name, error);

                    foreach (var layerContext2 in contexts)
                    {
                        layerContext2.Layer?.Dispose();
                    }

                    throw;
                }

                order++;
            }

            // Dummy create layers
            m_Layers = contexts.Select(context => context.Layer).ToList();

            foreach (var layerContext in contexts)
            {
                m_Root.InsertLayer(layerContext.Layer);
            }

            m_Root.CommitStructure();

            CurrentFolderMetaName = ObjectNameProvider.GetCanonicName(".");
            ParentFolderMetaName = ObjectNameProvider.GetCanonicName("..");

            Storage.Deserialize();
        }

        internal static void ThrowInvalidContextException()
        {
            throw new ArgumentException("Given context is not valid VV context");
        }

        private LayerBase CreateLayer(ILayerBuilder layerFactory, WW.VV.Common.Configuration.LayerBase layerConfiguration, uint order)
        {
            LayerBase layer = layerFactory.CreateLayer(this, layerConfiguration);

            layer.UpdateOrder(order);

#warning tODO Use local var, don't write to ro
            if (layerConfiguration.ID.HasValue == false)
            {
                layerConfiguration.ID = m_NextLayerID++;
            }

            layer.UpdateID(layerConfiguration.ID.Value);

            return layer;
        }

        // TODO: This is a hack to allow cache copying in restart tests. I need better setop logic for volumes to be able to avoid this
        public Cache Cache { get; private set; }

        // TODO: This is a hack to allow store copying in restart tests. I need better setop logic for volumes to be able to avoid this
        public ILocalStore BlockStore { get; set; }
        public StorageManager Storage { get; private set; }

        public HierachyLockNodeContext RootLockContext => m_RootLockContext;

        public CanonicObjectName ParentFolderMetaName { get; internal set; }
        public CanonicObjectName CurrentFolderMetaName { get; internal set; }
        public ILogger Logger => m_Logger;

        private readonly IoRequestContextFactory m_IRCFactory = new();

        public int RegisterFactory(ISubContextFactory factory)
        {
            return m_IRCFactory.RegisterFactory(factory);
        }
        internal IoRequestContext CreateIoRequestContext()
        {
            return m_IRCFactory.Create(Cache, m_Logger);
        }
        public IoRequestContext CreateRequestContext()
        {
            return CreateIoRequestContext();
        }
        public IIoRequestContext CreateIRequestContext()
        {
            return CreateRequestContext();
        }

        public void ReleaseContext(IoRequestContext context, ContextFlags flags)
        {
            try
            {
                if ((flags & ContextFlags.Bound) == ContextFlags.Bound)
                {
                    UnbindRequestContext(context);
                }
            }
            finally
            {
                if ((flags & ContextFlags.Allocated) == ContextFlags.Allocated)
                {
                    DestroyIoRequestContext(context);
                }
            }
        }
        public IoRequestContext EnsureTerminalContext(IIoRequestContext? context, out ContextFlags flags)
        {
            if (context is IoRequestContext realContext)
            {
                flags = ContextFlags.None;

                return realContext;
            }

            return GetContext(context, out flags);
        }

        public IoRequestContext GetContext(IIoRequestContext? context, out ContextFlags flags)
        {
            flags = ContextFlags.None;

            if (context is not IoRequestContext realContext)
            {
                realContext = CreateIoRequestContext();
                flags |= ContextFlags.Allocated;
            }

            try
            {
                if (BindContext(realContext))
                {
                    flags |= ContextFlags.Bound;
                }

                return realContext;
            }
            catch
            {
                if ((flags & ContextFlags.Allocated) == ContextFlags.Allocated)
                {
                    DestroyIoRequestContext(realContext);
                }

                throw;
            }
        }

        class TerminalIoOpContext : IIoOpContext
        {
            public FrameContext FrameContext => throw new NotSupportedException("Serialization is not supported by this context");

            public void Release(IoRequestContext ioRequestContext)
            {
                throw new NotSupportedException("Release is not supported by this context");
            }
        }

        public IoRequestContext GetTerminalContext(out ContextFlags flags)
        {
            IoRequestContext? context = CreateIoRequestContext();

            flags = ContextFlags.Allocated;
            context.SC = new TerminalIoOpContext();

            return context;
        }

        internal bool BindContext(IoRequestContext context)
        {
            if (context.SC != null)
            {
                return false;
            }

            context.SC = Storage.AcquireStorageContext(context);

            return true;
        }
        internal void UnbindRequestContext(IoRequestContext context)
        {
            Storage.ReleaseStorageContext(context, context.SC);
            context.SC = null;
        }
        internal void DestroyIoRequestContext(IoRequestContext context)
        {
            //Storage.ReleaseStorageContext(context.SC);
        }

        public WW.VV.Common.Configuration.Volume? GetVolumeConfiguration()
        {
            return m_InitialConfiguration?.Clone();
        }

        /// <summary>
        /// Obtains accessor - handle wrapper - to a volume object (file, directory) as requested by parameters.
        /// </summary>
        /// <returns>
        /// Accessor to the volume object, or dummy/error/..
        /// </returns>
        /// <remarks>
        /// This is intended to be the primary entry point into the volume.
        /// </remarks>
        //TODO: signature & doc.
        public IVolumeObjectAccessor? GetVolumeObjectAccessor(CanonicObjectPath path, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, ref VOAQueryResult queryResult, IIoRequestContext? context = null)
        {
            if (context is IoRequestContext ioRequestContext)
            {
                return GetVolumeObjectAccessorWithContext(ioRequestContext, path, accessFlags, shareMode, disposition, options, ref queryResult);
            }
            else if (context != null)
            {
                Volume.ThrowInvalidContextException();
            }

            return GetVolumeObjectAccessorWithoutContext(path, accessFlags, shareMode, disposition, options, ref queryResult);
        }

        private IVolumeObjectAccessor? GetVolumeObjectAccessorWithoutContext(CanonicObjectPath path, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, ref VOAQueryResult queryResult)
        {
            IoRequestContext ioRequestContext = CreateIoRequestContext();

            try
            {
                return GetVolumeObjectAccessorWithContext(ioRequestContext, path, accessFlags, shareMode, disposition, options, ref queryResult);
            }
            finally
            {
                DestroyIoRequestContext(ioRequestContext);
            }
        }
        private IVolumeObjectAccessor? GetVolumeObjectAccessorWithContext(IoRequestContext ioRequestContext, CanonicObjectPath path, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, ref VOAQueryResult queryResult)
        {
            try
            {
                BindContext(ioRequestContext);

                return GetVolumeObjectAccessorExternal(ioRequestContext, path, accessFlags, shareMode, disposition, options, ref queryResult);
            }
            finally
            {
                UnbindRequestContext(ioRequestContext);
            }
        }

        internal IVolumeObjectAccessor? GetVolumeObjectAccessorExternal(IoRequestContext context, CanonicObjectPath path, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, ref VOAQueryResult queryResult)
        {
            context.LockHierarchyRootNode(m_RootLockContext, LockMode.Read);

            try
            {
                return GetVolumeObjectAccessor(context, path, accessFlags, shareMode, disposition, options, null, ref queryResult);
            }
            finally
            {
                context.PopHLocks(context);
            }
        }

        public IVolumeObjectAccessor? GetVolumeObjectAccessorNoHLock(IoRequestContext context, CanonicObjectPath path, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, LayerBase? startAfterLayer, ref VOAQueryResult queryResult)
        {
            int locks = context.HLocks.Count;

            if (locks == 0)
            {
                context.LockHierarchyRootNode(m_RootLockContext, LockMode.Read);
            }

            try
            {
                return GetVolumeObjectAccessor(context, path, accessFlags, shareMode, disposition, options, startAfterLayer, ref queryResult);
            }
            finally
            {
                while (context.HLocks.Count > locks)
                {
                    context.HLocks.Pop().Release(context);
                }
            }
        }

        public IVolumeObjectAccessor? GetVolumeObjectAccessor(IoRequestContext context, CanonicObjectPath path, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, LayerBase? startAfterLayer, ref VOAQueryResult queryResult)
        {
            return m_Root.GetVolumeObjectAccessor(context, path, accessFlags, shareMode, disposition, options, startAfterLayer, ref queryResult);
        }

        public IList<LayerBase> GetLayers()
        {
#warning TODO: Provide read-only version
            return m_Layers;
        }

        /// <summary>
        /// Lock context representing root of the volume hierarchy.
        /// </summary>
        private HierachyLockNodeContext m_RootLockContext = HierachyLockNodeContext.CreateRoot();

        public CanonicObjectName GetCanonicObjectName(string name)
        {
            return ObjectNameProvider.GetCanonicName(name);
        }
        public ObjectName GetObjectName(string name)
        {
            return ObjectNameProvider.GetName(name);
        }

        public CanonicObjectPath? GetObjectPath(string path)
        {
            return CanonicObjectPath.CreatePath(ObjectNameProvider, path);
        }

        public SystemErrorCode MoveFile(IoRequestContext ioRequestContext, LayerBase layer, IVolumeObjectAccessor sourceAccessor, CanonicObjectPath targetPath, bool replaceIfExists)
        {
            CanonicObjectPath sourcePath = sourceAccessor.Path;

            Debug.Assert(sourcePath.Root != null);
            Debug.Assert(targetPath.Root != null);

            CanonicObjectPathElement sourcePathPivot = sourcePath.Root;
            CanonicObjectPathElement targetPathPivot = targetPath.Root;

            //// If immediate prefix matches I don't need the lock on > current < node (= root here)
            //LockMode lockMode = (sourcePathPivot.Content.Equals(targetPathPivot.Content) ? LockMode.Read : LockMode.Write);

            //ioRequestContext.PushHierarchyLock(m_RootLockContext.Acquire(lockMode));
            try
            {
                return m_Root.MoveFile(ioRequestContext, layer, sourceAccessor, replaceIfExists, sourcePathPivot, targetPathPivot);
            }
            finally
            {
                // TODO This may be a bug
                ioRequestContext.PopHLocks(ioRequestContext);
            }
        }

        public SystemErrorCode MoveDirectory(IoRequestContext ioRequestContext, LayerBase layer, IVolumeObjectAccessor sourceAccessor, CanonicObjectPath targetPath)
        {
            CanonicObjectPath sourcePath = sourceAccessor.Path;

            Debug.Assert(sourcePath.Root != null);
            Debug.Assert(targetPath.Root != null);

            CanonicObjectPathElement sourcePathPivot = sourcePath.Root;
            CanonicObjectPathElement targetPathPivot = targetPath.Root;

            // TODO this commented-out code was inherited from file version, not sure about its necessity
            //// If immediate prefix matches I don't need the lock on > current < node (= root here)
            //LockMode lockMode = (sourcePathPivot.Content.Equals(targetPathPivot.Content) ? LockMode.Read : LockMode.Write);

            //ioRequestContext.PushHierarchyLock(m_RootLockContext.Acquire(lockMode));
            try
            {
                return m_Root.MoveDirectory(ioRequestContext, layer, sourceAccessor, sourcePathPivot, targetPathPivot);
            }
            finally
            {
                // TODO This may be a bug
                ioRequestContext.PopHLocks(ioRequestContext);
            }
        }

        public SystemErrorCode TryMarkDirectoryForDeletion(IoRequestContext ioRequestContext, CanonicObjectPath targetPath, LayerBase layer, object targetHint)
        {
            try
            {
                return m_Root.TryMarkDirectoryForDeletion(ioRequestContext, targetPath, targetPath?.Root, layer, targetHint);
            }
            finally
            {
                ioRequestContext.PopHLocks(ioRequestContext);
            }
        }

        public SystemErrorCode DeleteFile(IoRequestContext ioRequestContext, LayerBase layer, CanonicObjectPath path)
        {
            try
            {
                return m_Root.DeleteFile(ioRequestContext, layer, path.Root);
            }
            finally
            {
                ioRequestContext.PopHLocks(ioRequestContext);
            }
        }
        public SystemErrorCode DeleteDirectory(IoRequestContext ioRequestContext, LayerBase layer, CanonicObjectPath path)
        {
            try
            {
                return m_Root.DeleteDirectory(ioRequestContext, layer, path.Root);
            }
            finally
            {
                ioRequestContext.PopHLocks(ioRequestContext);
            }
        }

        // TODO : this will yield '2' as first value; '1' is used as local layer root. I need to clarify local ID semantics and perhaps move the ID gen there
        private ulong m_NextObjectID = 1;
        private bool disposedValue;

        // TODO: Move this to layer
        public ulong GetObjectID()
        {
            return Interlocked.Increment(ref m_NextObjectID);
        }

        public DbgVolumeDescriptor DbgGetVolumeDescriptor()
        {
            return new DbgVolumeDescriptor()
            {
                VolumeConfiguration = m_InitialConfiguration.Clone(),
                DynamicContent = m_Layers.OfType<ISerializableLayer>().Select(x => x.DbgGetDescriptor()).OrderBy(x => x.Order).ToList()
            };
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    ReportStats();

                    m_BackgroundTicker.Dispose();

                    // This forces new frame in storage so I have clearly delimited extent of what should be flushed in frame terms.
                    Storage.ForceFrame();

                    if (m_Layers != null)
                    {
                        using IoRequestContext context = GetContext(null, out ContextFlags flags);

                        try
                        {
                            foreach (var layer in m_Layers)
                            {
                                if (layer.Flush(context) == false)
                                {
                                    Logger.LogError("Failed to finalize layer {Name}", layer.Name);
                                }
                            }
                        }
                        finally
                        {
                            ReleaseContext(context, flags);
                        }
                    }

                    // Now all layers are flushed and there is no more serializable content there

                    foreach (var component in m_Components)
                    {
                        component.Dispose();
                    }

                    m_Components.Clear();

                    Storage.Uninitialize();
                    Storage.Dispose();
                    Storage = null!;

                    if (m_Layers != null)
                    {
                        using IoRequestContext context = GetTerminalContext(out ContextFlags flags);

                        try
                        {
                            foreach (var layer in m_Layers)
                            {
                                layer.ReleaseInterLayerLinks(context);
                            }
                        }
                        finally
                        {
                            ReleaseContext(context, flags);
                        }
                    }

                    if (m_Layers != null)
                    {
                        foreach (var layer in m_Layers)
                        {
                            layer.Dispose();
                        }

                        m_Layers = null!;
                    }

                    BlockStore.Dispose();
                    this.BlockStore = null!;

                    m_RootLockContext.Dispose();
                    m_RootLockContext = null!;

                    if (m_Components != null)
                    {
                        foreach (var component in m_Components)
                        {
                            // component.Dispose();
                        }
                    }

                    this.m_Root = null!;
                }

                disposedValue = true;
            }
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        public event IVolume.VolumeFailureDelegate VolumeFailure;
        public event IVolume.VolumeStatsDelegate ReportStats0;

        public void Fail(string message)
        {
            VolumeFailure?.Invoke(message);
        }

        private Stats m_LastReportedStats = Stats.Zero;
        private DateTime m_LastStatsReportTime = DateTime.UtcNow;

        internal void ReportStats()
        {
            Stats current = IoStats.GetCurrentStats();
            DateTime now = DateTime.UtcNow;

            StatsDelta delta = new() { Initial = m_LastReportedStats, Final = current, FrameDuration = now - m_LastStatsReportTime };

            if (delta.IOPS != 0)
            {
                Logger.LogInformation("IO stats: {iopsPerSecond}/s ({iops} total)\r\n\tSpan: {span}\r\n\tRead ops: {readOps} ({readOpsPerSecond}/s, {readOpsTotal} total)\r\n\tAll entries enum ops: {allEntriesEnumOps} ({allEntriesEnumOpsPerSecond}/s, {allEntriesEnumOpsTotal} total)\r\n\tSingle entry enum ops: {singleEntryEnumOps} ({singleEntryEnumOpsPerSecond}/s, {singleEntryEnumOpsTotal} total)",
                delta.IOPSPerSecond, delta.IOPS, delta.FrameDuration,
                delta.ReadOps, delta.ReadOpsPerSecond, current.ReadOps,
                delta.AllEntriesEnumOps, delta.AllEntriesEnumOpsPerSecond, current.AllEntriesEnumOps,
                delta.SingleEntryEnumOps, delta.SingleEntryEnumOpsPerSecond, current.SingleEntryEnumOps);
            }

            m_LastReportedStats = current;
            m_LastStatsReportTime = now;
            
            ReportStats0?.Invoke();
        }

        internal void OnBackgroundTasksTick()
        {
            var layers = GetLayers();

            if (layers != null)
            {
                foreach (var layer in GetLayers())
                {
                    layer.OnBackgroundTasksTick();
                }
            }

            lock (m_Components)
            {
                // TODO: Stable collection outside the lock as with layers
                foreach (ITickedVolumeComponent component in m_Components.OfType<ITickedVolumeComponent>())
                {
                    component.Tick();
                }
            }

            BlockStore.DoMaintenance();
        }

        public void RegisterComponentType<ComponentType>(Func<IVolume, IVolumeComponent> activator) where ComponentType : class, IVolumeComponent
        {
            m_ComponentRegistrations.Add(typeof(ComponentType), activator);
        }

        public ComponentType? GetComponentByType<ComponentType>(Func<ComponentType, bool>? filterPredicate = null, bool createIfNeeded = false) where ComponentType : class, IVolumeComponent
        {
            Func<Volume, IVolumeComponent>? activator;

            lock (m_Components)
            {
                var candidates = m_Components.OfType<ComponentType>();

                if (filterPredicate != null)
                {
                    candidates = candidates.Where(filterPredicate);
                }

                if (candidates.Any())
                {
                    return candidates.FirstOrDefault();
                }

                if ((createIfNeeded == false) || (m_ComponentRegistrations.TryGetValue(typeof(ComponentType), out activator) == false))
                {
                    return null;
                }
            }

            ComponentType? component = activator(this) as ComponentType;

            if (component != null)
            {
                RegisterComponent(component);
            }

            return component;
        }

        public void RegisterComponent(IVolumeComponent component)
        {
            lock (m_Components)
            {
                m_Components.Add(component);
            }
        }

        public void BeforeUnmount()
        {
            var layers = GetLayers();

            if (layers != null)
            {
                foreach (var layer in layers)
                {
                    layer.OnBeforeUnmount();
                }
            }
        }

        public string Label => m_InitialConfiguration.Label;

        public bool GetFreeDiskSpace(out ulong freeDiskSpace)
        {
            return BlockStore.GetFreeDiskSpace(out freeDiskSpace);
        }

        internal void EnumerateIdoForPath(IoRequestContext context, CanonicObjectPath? path, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos)
        {
            m_Root.EnumerateIdoForPath(context, path?.Root, infos);
        }

        public bool UseCache => (Cache != null);
        public uint MaximumCacheSize => Cache.MaximumCacheSize;
        public string StorePath => (BlockStore as WW.VV.Core.Stores.OnDemandStore).RootPath;

    }

    [Flags]
    public enum ContextFlags
    {
        None = 0,
        Allocated = 1,
        Bound = 2
    }
}