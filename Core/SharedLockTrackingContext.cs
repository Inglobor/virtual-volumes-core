using System.Diagnostics;

namespace WW.VV.Core
{
    public class SharedLockTrackingContext : IDisposable
    {
        internal SharedLockTrackingContext()
        {
        }

        public CacheBlock? Block { get; private set; }

        /// <summary>
        /// Attaches share-locked block to the context to be tracked for release.
        /// </summary>
        public void Bind(CacheBlock block)
        {
            Debug.Assert(Block == null);

            Block = block;
        }
        public void Release(IoRequestContext context)
        {
            ReleaseInternal();
            context.ReleaseSharedLockTrackingContext(this);
        }
        public void Release()
        {
            Debug.Assert(Block != null);

            ReleaseInternal();
        }

        private void ReleaseInternal()
        {
            Block.ReleaseShareableLock();
            Block = null;
        }

        public void Dispose()
        {
            Block?.ReleaseShareableLock();
        }

        public static SharedLockTrackingContext AcquireAndBind(IoRequestContext ioRequestContext, CacheBlock loadedCacheBlock)
        {
            SharedLockTrackingContext context = ioRequestContext.AcquireSharedLockTrackingContext();

            context.Bind(loadedCacheBlock);

            return context;
        }
    }
}
