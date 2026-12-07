using WW.VV.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;

namespace WW.VV.Layers.Perforce.Workspace
{
    class SubContext : ISubContext
    {
        public IContentServerRequestContext ServerCtx { get; init; }

        public SubContext(IContentServerRequestContext serverCtx)
        {
            ServerCtx = serverCtx;
        }

        // Hierarchy locks taken are only valid for the duration of the request.
        private Stack<HandleWrapper> m_WrapperCache = new();

        public HandleWrapper AcquireHandleWrapper()
        {
            if (m_WrapperCache.Count > 0)
            {
                return m_WrapperCache.Pop();
            }

            return new HandleWrapper();
        }
        public void ReleaseHandleWrapper(HandleWrapper context)
        {
            context.Clear();
            m_WrapperCache.Push(context);
        }
    }
}
