using WW.VV.Common.Paths;

namespace WW.VV.Core.APIs
{
    public interface INamedObject
    {
        CanonicObjectName Name { get; }
    }
}