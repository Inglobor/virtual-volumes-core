using WW.VV.Common.Paths;

namespace WW.VV.Core.APIs
{
    public struct CanonicObjectPathBuilder
    {
        private CanonicObjectPathElement? m_Head;
        private CanonicObjectPathElement? m_Tail;

        public void Append(CanonicObjectPathElement element)
        {
            if (m_Tail == null)
            {
                m_Tail = element;
                m_Head = element;
            }
            else
            {
                m_Tail.Next = element;
                m_Tail = element;
            }
        }

        public void Append(ICanonicElementCache cache, CanonicObjectName name)
        {
            var element = cache.Acquire2();
            
            element.Bind(name);

            Append(element);
        }

        public void Append(IIoRequestContext context, CanonicObjectName name)
        {
            var element = new CanonicObjectPathElement(name);

            Append(element);
        }

        public static CanonicObjectPath? ToCanonicObjectPath(CanonicObjectPathElement? element)
        {
            return ((element == null) ? null : new CanonicObjectPath(element));
        }
        public CanonicObjectPath? ToCanonicObjectPath()
        {
            if (m_Head == null)
            {
                return null;
            }

            return new CanonicObjectPath(m_Head);
        }
        public CanonicObjectPath? ToCanonicObjectPath(ICanonicElementCache cache)
        {
            if (m_Head == null)
            {
                return null;
            }

            CanonicObjectPath instance = cache.Acquire3();

            instance.Bind(m_Head);

            return instance;
        }
        public CanonicObjectPathElement? ToCanonicObjectPathElements()
        {
            return m_Head;
        }

        public void Append(CanonicObjectPath? path)
        {
            CanonicObjectPathElement? current = path?.Root;

            while (current != null)
            {
                Append(current.Clone());
                current = current.Next;
            }
        }
    }
}