using Microsoft.Extensions.Logging;

using System.CodeDom;
using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;

using WW.VV.Common;
using WW.VV.Common.Configuration;
using WW.VV.Common.OpSync.Generic2;
using WW.VV.Common.Paths;
using WW.VV.Core.APIs;
using WW.VV.Core.Stores;

namespace WW.VV.Core
{
    public class IoRequestContext: IDisposable, IIoRequestContext
    {
        protected bool disposedValue;

        ~IoRequestContext()
        {
            Dispose(disposing: false);
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        // Sub-contexts - dynamic/layer-specific contexts
        private List<ISubContext>? m_SubContexts;

        internal void AddSubContext(ISubContext subContext)
        {
            if (m_SubContexts == null)
            {
                m_SubContexts = new();
            }

            m_SubContexts.Add(subContext);
        }
        public ContextType GetSubContext<ContextType>(int index) where ContextType: class, ISubContext
        {
            Debug.Assert((m_SubContexts != null) && (index < m_SubContexts.Count) && (m_SubContexts[index] is ContextType));

            return (m_SubContexts[index] as ContextType)!;
        }

        public (uint Depth, LockMode Mode) HLockLevel => (HLocks.Peek().BoundContext.Depth, HLocks.Peek().Mode);

        internal IoRequestContext(Cache cache, ILogger? logger = null, int scratchBufferSize = 512 * 1024)
        {
            Cache = cache;
            Logger = logger ?? NullLogger.Instance;

#warning TODO: Temporary hack, I need a buffer manager
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                scratchBufferSize *= 64;
            }

            ScratchSpace = new byte[scratchBufferSize];
            PinnedScratchSpace = GCHandle.Alloc(ScratchSpace, GCHandleType.Pinned);
        }

        public static IoRequestContext DbgCreate()
        {
            return new(null);
        }

        public ILogger Logger { get; init; }

        public Cache Cache { get; set; }
        public bool OverrideWriteAccessCheck { get; set; }
        public IIoOpContext SC { get; internal set; }

        public Stack<HierarchyLockAcquisitionContext> HLocks = new();

        public void PushHierarchyLock(HierarchyLockAcquisitionContext lockContext)
        {
            HLocks.Push(lockContext);
        }

        public void PopHLocks(IoRequestContext ioRequestContext)
        {
            while (HLocks.Any())
            {
                HLocks.Pop().Release(ioRequestContext);
            }
        }
        public void PopHLock(IoRequestContext ioRequestContext)
        {
            HLocks.Pop().Release(ioRequestContext);
        }

        public void LockHierarchyRootNode(HierachyLockNodeContext lockRoot, LockMode lockMode)
        {
            PushHierarchyLock(lockRoot.Acquire(this, lockMode));
        }

        public void LockHierarchySubNode(CanonicObjectName name, LockMode lockMode)
        {
            if (HLocks.Count == 0)
            {
                throw new InvalidOperationException("Attempting to lock sub-node in hierarchy without root locked");
            }

            PushHierarchyLock(HLocks.Peek().BoundContext.GetSubLock(this, name, lockMode));
        }

        public void LockHierarchyNode(HierachyLockNodeContext lockRoot, CanonicObjectName name, LockMode lockMode)
        {
            if (HLocks.Count > 0)
            {
                LockHierarchySubNode(name, lockMode);
            }
            else
            {
                LockHierarchyRootNode(lockRoot, lockMode);
            }
        }


        private readonly Stack<SharedLockTrackingContext> m_SharedLockTrackingContextCache = new();

        public SharedLockTrackingContext AcquireSharedLockTrackingContext()
        {
            SharedLockTrackingContext context;

            if (m_SharedLockTrackingContextCache.Count == 0)
            {
                context = new();
            }
            else
            {
                context = m_SharedLockTrackingContextCache.Pop();
            }

            return context;
        }
        public void ReleaseSharedLockTrackingContext(SharedLockTrackingContext context)
        {
            Debug.Assert(context.Block == null);

            m_SharedLockTrackingContextCache.Push(context);
        }

        private readonly Stack<CacheBlockLoadContext> m_CacheBlockLoadContextCache = new();

        public CacheBlockLoadContext AcquireCacheBlockLoadContext()
        {
            if (m_CacheBlockLoadContextCache.Count == 0)
            {
                return new();
            }
            else
            {
                return m_CacheBlockLoadContextCache.Pop();
            }
        }
        public void ReleaseCacheBlockLoadContext(CacheBlockLoadContext context)
        {
            context.Clear();

            m_CacheBlockLoadContextCache.Push(context);
        }

        private FrameContext.IoOpContext m_CachedIoOpContext = new();

        internal FrameContext.IoOpContext AcquireCachedIoOpContext()
        {
            return m_CachedIoOpContext;
        }

        internal void ReleaseCachedIoOpContext(FrameContext.IoOpContext context)
        {
            Debug.Assert(object.ReferenceEquals(context, m_CachedIoOpContext));
            Debug.Assert(context.FrameContext == null);
        }

        #region CacheBlockWaitToken caching
        private CacheBlockWaitToken? m_CacheBlockWaitTokenCache = new();

        public CacheBlockWaitToken AcquireCacheBlockWaitToken()
        {
            Debug.Assert(m_CacheBlockWaitTokenCache != null, "Unexpected: multiple concurrent IO requests in one IO operation, or a leak");

            CacheBlockWaitToken token;

            if (m_CacheBlockWaitTokenCache == null)
            {
                token = new();
            }
            else
            {
                token = m_CacheBlockWaitTokenCache;
                m_CacheBlockWaitTokenCache = null;
            }

            token.OnAcquired();

            return token;
        }
        public void ReleaseCacheBlockWaitToken(CacheBlockWaitToken context)
        {
            Debug.Assert(m_CacheBlockWaitTokenCache == null, "Unexpected: multiple concurrent IO requests in one IO operation, or a multiple releases");

            context.OnReleased();

            m_CacheBlockWaitTokenCache = context;
        }
        #endregion

        // TODO: This should be smaller and larger ones borrowed on the fly?
        public byte[] ScratchSpace { get; init; }
        public GCHandle PinnedScratchSpace { get; init; }

        public void Reset()
        {
            OverrideWriteAccessCheck = default;
        }

        // Hierarchy locks taken are only valid for the duration of the request.
        private Stack<HierarchyLockAcquisitionContext> m_HLockContexts = new();

        public HierarchyLockAcquisitionContext PopHLockContext()
        {
            if (m_HLockContexts.Count > 0)
            {
                return m_HLockContexts.Pop();
            }

            return new HierarchyLockAcquisitionContext();
        }
        public void PushHLockContext(HierarchyLockAcquisitionContext context)
        {
            m_HLockContexts.Push(context);
        }

        public ICanonicElementCache CanonicObjectNameCache { get; init; } = new SingleThreadCanonicObjectNameCache();

        // TODO: Proper get/set/cache?
        private readonly Dictionary<CanonicObjectName, VolumeObjectEnumInfo> m_EnumInfos = new();

        public Dictionary<CanonicObjectName, VolumeObjectEnumInfo> EnumInfos
        {
            get
            {
                m_EnumInfos.Clear();

                return m_EnumInfos;
            }
        }

        private readonly Stack<Dictionary<ulong, CacheBlockAdapter>> m_CacheBlockSetCache = new();

        public Dictionary<ulong, CacheBlockAdapter> AcquireCacheBlockSet()
        {
            if (m_CacheBlockSetCache.Count == 0)
            {
                return new();
            }
            else
            {
                return m_CacheBlockSetCache.Pop();
            }
        }
        public void ReleaseCacheBlockSet(Dictionary<ulong, CacheBlockAdapter> context)
        {
            context.Clear();

            m_CacheBlockSetCache.Push(context);
        }

        public ControlContext<object> GenericControlContext { get; init; } = new();

        public StringBuilder StringBuilder { get; } = new();

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    Debug.Assert(m_CacheBlockWaitTokenCache != null, "Unexpected: leak");

                    m_CacheBlockWaitTokenCache.Dispose();

                    GenericControlContext.Dispose();
                }

                PinnedScratchSpace.Free();
                // ScratchSpace = null!;

                                // TODO: set large fields to null
                disposedValue = true;
            }
        }
    }

    public struct IoRequestResult
    {
        public bool Result { get; init; }

        public IoRequestResult(bool result)
        {
            Result = result;
        }

        public bool IsFailure => (Result == false);

        public static readonly IoRequestResult Success = new IoRequestResult(true);
    }

    public enum LockMode
    {
        Undefined,
        Read,
        Write,
    }
}