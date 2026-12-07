using WW.VV.Common.Paths;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist
{
    abstract class RuntimeNodeBase
    {
        public abstract string Name { get; }
        public virtual ReadOnlyMemory<char> Name2 => Name.AsMemory();

        public virtual CanonicObjectName Name3 => null;
    }
}
