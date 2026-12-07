using WW.VV.Common.Paths;

namespace WW.VV.Core.APIs
{
    public interface ICanonicElementCache: ICanonicObjectNameCache
    {
        CanonicObjectPathElement Acquire2();
        CanonicObjectPath Acquire3();
        void Release(CanonicObjectPathElement? element);
        void Release2(CanonicObjectPathElement? element);
        void Release(CanonicObjectPath? path);
    }
}