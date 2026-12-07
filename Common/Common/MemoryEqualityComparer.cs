using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;

namespace WW.VV.Common
{
    /// <summary>
    /// Comparer for memory ranges.
    /// </summary>
    public class MemoryEqualityComparer<T> : IEqualityComparer<ReadOnlyMemory<T>> where T : IEquatable<T>
    {
        public static readonly MemoryEqualityComparer<T> Instance = new MemoryEqualityComparer<T>();

        public bool Equals(ReadOnlyMemory<T> x, ReadOnlyMemory<T> y)
        {
            if (x.Length != y.Length)
            {
                return false;
            }

            for (int index = 0; index < x.Length; ++index)
            {
                if (x.Span[index].Equals(y.Span[index]) == false)
                {
                    return false;
                }
            }

            return true;
        }

        public int GetHashCode([DisallowNull] ReadOnlyMemory<T> obj)
        {
            int hash = 0;

            for (int i = 0; i < obj.Length; ++i)
            {
                hash = HashCode.Combine(hash, obj.Span[i].GetHashCode());
            }

            return hash;
        }
    }
}