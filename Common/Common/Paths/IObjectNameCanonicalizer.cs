using WW.VV.Common.Paths;

namespace WW.VV.Common.Paths
{
    /// <summary>
    /// Defines object name canonicalization functionality.
    /// </summary>
    public interface IObjectNameCanonicalizer
    {
        public CanonicObjectName GetCanonicName(ObjectName name);
    }

    /// <summary>
    /// Defines canonic object name building functionality.
    /// </summary>
    public interface ICanonicObjectNameBuilder
    {
        public CanonicObjectName GetCanonicName(string name, ICanonicObjectNameCache? cache = null);
        public CanonicObjectName GetCanonicName(ReadOnlySpan<char> name, ICanonicObjectNameCache? cache = null, string? originalName = null);
    }

    public interface IObjectNameProvider : IObjectNameBuilder, ICanonicObjectNameBuilder, IObjectNameCanonicalizer
    {
    }

    public interface ICanonicObjectNameCache
    {
        CanonicObjectName Acquire();
        void Release(CanonicObjectName instance);
    }
}