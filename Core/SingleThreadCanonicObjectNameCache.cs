using System.IO;
using System.Xml.Linq;

using WW.VV.Common.Paths;
using WW.VV.Core.APIs;

namespace WW.VV.Core
{
    public class SingleThreadCanonicObjectNameCache: ICanonicElementCache
    {
        private Stack<CanonicObjectName> m_Cache = new();
        private Stack<CanonicObjectPathElement> m_Cache2 = new();

        public CanonicObjectName Acquire()
        {
            if (m_Cache.Any())
            {
                CanonicObjectName name = m_Cache.Pop();

                name.Dbg_SetCacheable();
                name.Reset();

                return name;
            }

            CanonicObjectName instance = new();

            instance.Dbg_SetCacheable();

            return instance;
        }
        public CanonicObjectPathElement Acquire2()
        {
            if (m_Cache2.Any())
            {
                return m_Cache2.Pop();
            }

            return new();
        }

        public void Release(CanonicObjectName instance)
        {
            instance.Dbg_CheckCacheable();

            m_Cache.Push(instance);
        }
        public void Release(CanonicObjectPathElement? instance)
        {
            CanonicObjectPathElement? current = instance;

            while (current != null)
            {
                CanonicObjectPathElement? next = current.Next;

                current.Content.Dbg_CheckCacheable();
    
                // TODO: Reset/Unbind fields
                m_Cache.Push(current.Content);

                current.Content = null;
                current.Next = null;

                m_Cache2.Push(current);

                current = next;
            }
        }
        public void Release2(CanonicObjectPathElement? instance)
        {
            CanonicObjectPathElement? current = instance;

            while (current != null)
            {
                CanonicObjectPathElement? next = current.Next;

                // TODO: Reset/Unbind fields
                // !!! No inner release !!!
                // Adjust naming/usage patterns to reflect this !!!
                // m_Cache.Push(current.Content);

                current.Content = null;
                current.Next = null;

                m_Cache2.Push(current);

                current = next;
            }
        }

        public void Release(CanonicObjectPath? path)
        {
            if (path != null)
            {
                Release(path.Root);

                path.OnReleaseToCache();
                m_Cache3.Push(path);
            }
        }

        // TODO: Make this more universal ~ single cache impl + instances per cacheable type
        private readonly Stack<CanonicObjectPath> m_Cache3 = new();

        public CanonicObjectPath Acquire3()
        {
            if (m_Cache3.Any())
            {
                CanonicObjectPath name = m_Cache3.Pop();

                return name;
            }

            return CanonicObjectPath.CreateCacheable();
        }
    }
}