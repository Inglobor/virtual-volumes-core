using WW.VV.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;

namespace WW.VV.Layers.Filter
{
    class SubContext : ISubContext
    {
        public SubContext()
        {
        }

        private readonly Stack<HandleWrapper> m_WrapperCache = new();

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
