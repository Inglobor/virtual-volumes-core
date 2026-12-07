using Microsoft.Win32.SafeHandles;

using System.Diagnostics;

using WW.VV.Common.OpSync.Generic2;


namespace WW.VV.Content.Perforce.ContentServer
{
    // TODO: this needs to be disposable!!!
    public class StandardContentServerRequestContext : IContentServerRequestContext
    {
        public ControlContext<SafeFileHandle> ControlContext { get; private set; } = new();

        internal ControlContext<SafeFileHandle> AcquireControlContext()
        {
            // TODO: Might need to mark this as used, at least in debug.
            ControlContext.OnAcquired();

            return ControlContext;
        }

        internal void ReleaseControlContext(ControlContext<SafeFileHandle> context)
        {
            System.Diagnostics.Debug.Assert(ReferenceEquals(context, ControlContext));

            context.OnReleased();
        }

        public FragmentedHandleGetResult FragmentedHandleGetResult { get; init; } = new();

        public ControlContext<FragmentedHandleGetResult> ControlContext2 { get; private set; } = new();

        internal ControlContext<FragmentedHandleGetResult> AcquireControlContext2()
        {
            // TODO: Might need to mark this as used, at least in debug.
            ControlContext2.OnAcquired();

            return ControlContext2;
        }

        internal void ReleaseControlContext(ControlContext<FragmentedHandleGetResult> context)
        {
            System.Diagnostics.Debug.Assert(ReferenceEquals(context, ControlContext2));

            context.OnReleased();
        }

        public ReferenceHolder<IFileContentProvider<StandardContentServerRequestContext>> ReferenceHolder { get; private set; } = ReferenceHolder<IFileContentProvider<StandardContentServerRequestContext>>.CreateForCache();
    }
}
