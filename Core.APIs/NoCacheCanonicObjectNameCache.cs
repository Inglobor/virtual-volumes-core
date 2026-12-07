using WW.VV.Common.Paths;

namespace WW.VV.Core.APIs
{
    public class NoCacheCanonicObjectNameCache: ICanonicElementCache
    {
        public CanonicObjectName Acquire()
        {
            return new();
        }
        public CanonicObjectPathElement Acquire2()
        {
            return new();
        }
        public CanonicObjectPath Acquire3()
        {
            return CanonicObjectPath.CreateCacheable();
        }

        public void Release(CanonicObjectName instance)
        {
        }
        public void Release(CanonicObjectPathElement? instance)
        {
        }
        public void Release2(CanonicObjectPathElement? instance)
        {
        }

        public  void Release(CanonicObjectPath? path)
        {
        }
    }
}