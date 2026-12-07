using System.Diagnostics;

namespace WW.VV.Core
{
    public class HierarchyLockAcquisitionContext
    {
        public LockMode Mode { get; private set; } = LockMode.Undefined;
        public HierachyLockNodeContext? LockNodeContext { get; private set; }

        public HierachyLockNodeContext BoundContext
        {
            get
            {
                Debug.Assert(LockNodeContext != null);

                return LockNodeContext;
            }
        }

        public string? DbgBindStack { get; private set; }

        internal void Bind(HierachyLockNodeContext nodeContext, LockMode mode)
        {
            LockNodeContext = nodeContext;
            Mode = mode;
        }

        internal void Release(IoRequestContext ioRequestContext)
        {
            Debug.Assert(LockNodeContext != null);

            LockNodeContext.Release(ioRequestContext, this);
        }
    }
}