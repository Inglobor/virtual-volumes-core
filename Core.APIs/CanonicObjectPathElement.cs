using WW.VV.Common.Paths;

namespace WW.VV.Core.APIs
{
    /// <summary>
    /// Wraps canonic object name for path building purposes.
    /// </summary>
    /// <remarks>
    /// Allows linkage of elements.
    /// 
    /// Not immutable intentionally, to facilitate path manipulation.
    /// </remarks>
    public partial class CanonicObjectPathElement
    {
        // TODO: Internalize again
        // public CanonicObjectName Content { get; internal set; }
        public CanonicObjectName Content { get; set; }
        // TODO: Internalize again
        //public CanonicObjectPathElement? Next { get; internal set; }
        public CanonicObjectPathElement? Next { get; set; }
        public uint Depth => 1 + (Next?.Depth ?? 0);

#warning needed?
        public CanonicObjectPathElement()
        {
        }
        public CanonicObjectPathElement(CanonicObjectName content)
        {
            Content = content;
        }

        public override string ToString()
        {
            return $"/{Content}{Next}";
        }
        public string ToPureString()
        {
            return $"/{Content.ToPureString()}{Next?.ToPureString()}";
        }

        public CanonicObjectPathElement? GetSubPath(uint currentDepth)
        {
            CanonicObjectPathElement? current = this;

            while (currentDepth > 0)
            {
                currentDepth--;

                if (current == null)
                {
                    throw new InvalidOperationException();
                }

                current = current.Next;
            }

            return current;
        }

        public CanonicObjectPathElement Clone()
        {
            return new(Content)
            {
                Next = Next?.Clone()
            };
        }

        public void Bind(CanonicObjectName content)
        {
            Content = content;
        }
    }
}