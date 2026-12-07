using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Core
{
    public class RangeSet: IComparer<Range>
    {
        private readonly List<Range> m_Ranges = new();

        /// <summary>
        /// Object to use for thread safe access.
        /// </summary>
        private object LockObject => this;

        /// <summary>
        /// Inserts given range to the set. This may involve merging with existing ranges.
        /// </summary>
        public void Insert(Range range)
        {
            lock (LockObject)
            {
                int rangeIndex = m_Ranges.BinarySearch(range, this);

                if (rangeIndex >= 0)
                {
                    // Found range which starts at the same offset as the one being inserted
                    if (m_Ranges[rangeIndex].Length >= range.Length)
                    {
                        // Wholly covered already
                        return;
                    }

                    // TODO: Replace this computation with method on the instance returning new instance ~ "Extend" etc.
                    m_Ranges[rangeIndex] = new(m_Ranges[rangeIndex].Start, range.Length);
                    ResolveSubsequentRanges(rangeIndex);

                    return;
                }

                rangeIndex = ~rangeIndex;

                ulong rangeEnd = range.End;

                if (rangeIndex > 0)
                {
                    ulong prevRangeEnd = m_Ranges[rangeIndex - 1].End;

                    if (prevRangeEnd >= range.Start)
                    {
                        // Can merge into preceding range
                        // TODO: Replace this computation with method on the instance returning new instance ~ "Extend" etc.
                        m_Ranges[rangeIndex - 1] = new(m_Ranges[rangeIndex - 1].Start, Math.Max(prevRangeEnd, rangeEnd) - m_Ranges[rangeIndex - 1].Start);

                        //Maybe consume the rest
                        ResolveSubsequentRanges(rangeIndex - 1);

                        return;
                    }
                }

                // New range starts _after_ preceding one ends (or there's no "preceding" one) - next larger is 'rangeIndex' -> actual range starts earlier
                if ((rangeIndex < m_Ranges.Count) && (m_Ranges.Count > 0) && (rangeEnd >= m_Ranges[rangeIndex].Start))
                {
                    Range replacement = new(range.Start, Math.Max(m_Ranges[rangeIndex].End, rangeEnd) - range.Start);

                    m_Ranges[rangeIndex] = replacement;

                    //Maybe consume the rest
                    ResolveSubsequentRanges(rangeIndex);

                    return;
                }

                // No ranges or starts later -> just insert
                m_Ranges.Insert(rangeIndex, range);
            }

            return;
        }

        private void ResolveSubsequentRanges(int baseRangeIndex)
        {
            // Consume? subsequent ranges
            int rangeIndex = baseRangeIndex + 1;
            bool doShakedown = false;

            while (rangeIndex < m_Ranges.Count)
            {
                if (m_Ranges[rangeIndex].Start > m_Ranges[baseRangeIndex].End)
                {
                    break;
                }

                doShakedown = true;

                if (m_Ranges[rangeIndex].End > m_Ranges[baseRangeIndex].End)
                {
                    m_Ranges[baseRangeIndex] = new(m_Ranges[baseRangeIndex].Start, m_Ranges[rangeIndex].End - m_Ranges[baseRangeIndex].Start);
                }

#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
                //m_Ranges[rangeIndex] = null;
#pragma warning restore CS8625 // Cannot convert null literal to non-nullable reference type.
                rangeIndex++;
            }

            if (doShakedown)
            {
                ShakeRanges(baseRangeIndex + 1, rangeIndex);
            }

            return;
        }

        private void ShakeRanges(int startOffset, int nextOffset)
        {
            int currentReadOffset = nextOffset, currentWriteOffset = startOffset;

            while (currentReadOffset < m_Ranges.Count)
            {
                m_Ranges[currentWriteOffset++] = m_Ranges[currentReadOffset++];
            }

            int removed = currentReadOffset - currentWriteOffset;

            m_Ranges.RemoveRange(m_Ranges.Count - removed, removed);
        }

        /// <summary>
        /// Determines whether the set contains given range in its entirety.
        /// </summary>
        public bool Contains(Range range)
        {
            int rangeIndex = m_Ranges.BinarySearch(range, this);

            if (rangeIndex >= 0)
            {
                return (m_Ranges[rangeIndex].Length >= range.Length);
            }

            rangeIndex = ~rangeIndex;

            if (rangeIndex == 0)
            {
                // Next larger is 0 -> actual range starts earlier
                return false;
            }

            return ((m_Ranges[rangeIndex - 1].Start <= range.Start) && (m_Ranges[rangeIndex - 1].End >= range.End));
        }
        /// <summary>
        /// Determines whether the set contains any part of given range.
        /// </summary>
        public bool Intersects(Range range)
        {
            lock (LockObject)
            {
                int rangeIndex = m_Ranges.BinarySearch(range, this);

                if (rangeIndex >= 0)
                {
                    return (m_Ranges[rangeIndex].Length > 0);
                }

                rangeIndex = ~rangeIndex;

                if (rangeIndex == 0)
                {
                    // Next larger is 0 -> actual range starts earlier
                    return (m_Ranges.Any() && m_Ranges[0].Start < range.End);
                }

                return (m_Ranges[rangeIndex - 1].End > range.Start);
            }
        }

        /// <summary>
        /// Yields end offset of the set.
        /// </summary>
        /// <returns>
        /// End offset of the last range offset-wise if any, 0 otherwise.
        /// </returns>
        public ulong GetEndOffset()
        {
            lock (LockObject)
            {
                if (m_Ranges.Count == 0)
                {
                    return 0;
                }

                return m_Ranges.Last().End;
            }
        }

        public int Compare(Range x, Range y)
        {
            return x.Start.CompareTo(y.Start);
        }

        public void Trim(ulong offset)
        {
            lock (LockObject)
            {
                int rangeToTrim = 0;

                while (rangeToTrim < m_Ranges.Count)
                {
                    // Find the range to trim & update it, drop every range beyond it
                    var range = m_Ranges[rangeToTrim];

                    if (range.End <= offset)
                    {
                        ++rangeToTrim;

                        continue;
                    }

                    if (range.Start < offset)
                    {
                        //range.Length = (offset - range.Start);
                        m_Ranges[rangeToTrim] = new(range.Start, offset - range.Start);
                        rangeToTrim++;
                    }

                    // Nuke everything starting with rangeToTrim since those are beyond the offset
                    m_Ranges.RemoveRange(rangeToTrim, m_Ranges.Count - rangeToTrim);

                    break;
                }
            }
        }

        public RangeSetDesciptor GetDescriptor()
        {
            return new RangeSetDesciptor() { Items = m_Ranges.Select(r => r.GetDescriptor()).ToArray() };
        }

        public static RangeSet LoadFromDescriptor(RangeSetDesciptor? descriptor)
        {
            RangeSet instance = new();

            if (descriptor != null)
            {
                instance.InitializeFromDescriptor(descriptor);
            }

            return instance;
        }

        private void InitializeFromDescriptor(RangeSetDesciptor descriptor)
        {
            if (descriptor.Items != null)
            {
                m_Ranges.AddRange(descriptor.Items.Select(d => new Range(d.Start, d.Length)));
            }
        }

        public override string ToString()
        {
            return String.Join("; ", m_Ranges);
        }

        public void Clear()
        {
            lock (LockObject)
            {
                m_Ranges.Clear();
            }
        }
    }

    public class RangeSetDesciptor
    {
        public RangeDesciptor[] Items { get; set; }
    }
    public class RangeDesciptor
    {
        public ulong Start { get; set; }
        public ulong Length { get; set; }
        public ulong End => Start + Length;

        public override string ToString()
        {
            return $"{Start:X08}+{Length:X08}";
        }
    }

    public readonly struct Range
    {
        public Range(ulong offset, ulong length)
        {
            Start = offset;
            Length = length;
        }

        public ulong Start { get; init; }
        public ulong Length { get; init; }
        public readonly ulong End => Start + Length;

        public readonly override string ToString()
        {
            return $"{Start:X08}+{Length:X08}";
        }

        internal readonly RangeDesciptor GetDescriptor()
        {
            return new() { Start = Start, Length = Length };
        }
    }
}
