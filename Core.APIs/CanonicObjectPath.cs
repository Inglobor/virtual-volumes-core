using WW.VV.Common.Paths;

namespace WW.VV.Core.APIs
{

    /// <summary>
    /// Represents hierarchy path composed of canonic object name elements.
    /// </summary>
    public partial class CanonicObjectPath
    {
        /// <summary>
        /// Root element of the path. The intent is that the root is never null as empty string is represented by null path.
        /// </summary>
        public CanonicObjectPathElement Root { get; private set; }
        public uint Depth => Root?.Depth ?? 0;

        public static uint GetDepth(CanonicObjectPath path)
        {
            return (path?.Depth ?? 0);
        }

        internal CanonicObjectPath(CanonicObjectPathElement element)
        {
            Root = element;
        }

        private CanonicObjectPath()
        {
        }

        private static readonly ICanonicElementCache s_DefaultObjectNameCache = new NoCacheCanonicObjectNameCache();

        /// <summary>
        /// Constructs object path instance.
        /// </summary>
        public static CanonicObjectPath? CreatePath(IObjectNameProvider objectNameProvider, string? logicalPath)
        {
            return CreatePath(objectNameProvider, logicalPath, s_DefaultObjectNameCache);
        }
        public static CanonicObjectPath? CreatePath(IObjectNameProvider objectNameProvider, string? logicalPath, ICanonicElementCache cache)
        {
            if (logicalPath == null)
            {
                return null;
            }

            CanonicObjectPathBuilder builder = new();
            int currentOffset = 0, endOffset = logicalPath.Length, segmentStart = 0;

            while (currentOffset < endOffset)
            {
                if ((logicalPath[currentOffset] == '\\') || (logicalPath[currentOffset] == '/'))      // This is the boundary of the segment
                {
                    if (segmentStart < currentOffset)       // There's valid segment there
                    {
                        // builder.Append(null!, objectNameProvider.GetCanonicName(logicalPath[segmentStart..currentOffset]));
                        builder.Append(cache, objectNameProvider.GetCanonicName(logicalPath.AsSpan(segmentStart, currentOffset - segmentStart), cache));
                    }

                    ++currentOffset;
                    segmentStart = currentOffset;
                }
                else
                {
                    ++currentOffset;
                }
            }

            if (segmentStart < currentOffset)       // There's valid segment there
            {
                builder.Append(cache, objectNameProvider.GetCanonicName(logicalPath.AsSpan(segmentStart, currentOffset - segmentStart), cache));
            }

            return builder.ToCanonicObjectPath(cache);
        }

        public string ToPureString()
        {
            return Root.ToPureString();
        }

        public override string ToString()
        {
            return $"{Root}";
        }

        public CanonicObjectPathElement? GetSubPath(uint currentDepth)
        {
            return Root?.GetSubPath(currentDepth);
        }
        public static CanonicObjectPathElement? GetSubPath0(CanonicObjectPath? path, uint depth)
        {
            if (depth == 0)
            {
                return path?.Root;
            }

            if (path == null)
            {
                throw new InvalidOperationException();
            }

            return path.GetSubPath(depth);
        }

        public static CanonicObjectPath? GetSubPath(CanonicObjectPath? path, uint depth)
        {
            return CanonicObjectPathBuilder.ToCanonicObjectPath(GetSubPath0(path, depth));
        }

        public CanonicObjectPathElement? GetParentPath(ICanonicElementCache cache)
        {
            CanonicObjectPathBuilder builder = new();
            CanonicObjectPathElement current = this.Root;

            while (current.Next != null)
            {
                builder.Append(cache, current.Content);
                current = current.Next;
            }

            return builder.ToCanonicObjectPathElements();
        }

        public CanonicObjectPathElement? GetParentPath()
        {
            return GetParentPath(s_DefaultObjectNameCache);
        }

        public CanonicObjectPath? GetParentPath2()
        {
            return GetParentPath2(s_DefaultObjectNameCache);
        }

        public CanonicObjectPath? GetParentPath2(ICanonicElementCache cache)
        {
            CanonicObjectPathElement? content = GetParentPath(cache);

            return CanonicObjectPathBuilder.ToCanonicObjectPath(content);
        }

        public CanonicObjectPath Clone()
        {
            return new(Root.Clone());
        }
        public void Append(CanonicObjectName objectName)
        {
            CanonicObjectPathElement last = Root;

            while (last.Next != null)
            {
                last = last.Next;
            }

            last.Next = new CanonicObjectPathElement(objectName);
        }

        /// <summary>
        /// Trims last path element from this path, in-place.
        /// </summary>
        public void InPlaceTrimEnd()
        {
            // TODO: Return it to cache...
            CanonicObjectPathElement? secondToLast = null;
            CanonicObjectPathElement last = Root;

            while (last.Next != null)
            {
                secondToLast = last;
                last = last.Next;
            }

            if (secondToLast != null)
            {
                secondToLast.Next = null;
            }
        }

        public static CanonicObjectPath? Clone(CanonicObjectPath? source)
        {
            return source?.Clone();
        }
        public static CanonicObjectPath Append(CanonicObjectPath? path, CanonicObjectName name)
        {
            if (path == null)
            {
                return new(new(name));
            }

            path.Append(name);

            return path;
        }

        public void Append(CanonicObjectPathElement path)
        {
            CanonicObjectPathElement last = Root;

            while (last.Next != null)
            {
                last = last.Next;
            }

            last.Next = path;
        }
        public static CanonicObjectPath Append(CanonicObjectPath? path, CanonicObjectPathElement suffix)
        {
            if (path == null)
            {
                return new(suffix);
            }

            path.Append(suffix);

            return path;
        }

        public static CanonicObjectPath CreateCacheable()
        {
            return new CanonicObjectPath();
        }

#pragma warning disable CS8625      // Cacheable
        public void OnReleaseToCache()
        {
            this.Root = null;
        }

        internal void Bind(CanonicObjectPathElement element)
        {
            this.Root = element;
        }
    }
}