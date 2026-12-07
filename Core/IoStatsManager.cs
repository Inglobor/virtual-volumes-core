using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Core
{
    public class IoStatsManager
    {
        private long m_ReadOps;
        private long m_AllEntriesEnumOps;
        private long m_SingleEntryEnumOps;

        public void OnReadOp()
        {
            Interlocked.Increment(ref m_ReadOps);
        }
        public void OnAllEntriesEnumOp()
        {
            Interlocked.Increment(ref m_AllEntriesEnumOps);
        }
        public void OnSingleEntryEnumOp()
        {
            Interlocked.Increment(ref m_SingleEntryEnumOps);
        }

        internal Stats GetCurrentStats()
        {
            Stats stats = new()
            {
                ReadOps = Interlocked.Read(ref m_ReadOps),
                AllEntriesEnumOps = Interlocked.Read(ref m_AllEntriesEnumOps),
                SingleEntryEnumOps = Interlocked.Read(ref m_SingleEntryEnumOps)
            };

            return stats;
        }

    }

    internal struct Stats
    {
        public static readonly Stats Zero = new();

        public long ReadOps { get; init; }
        public long AllEntriesEnumOps { get; init; }
        public long SingleEntryEnumOps { get; init; }
        public long AllOps => (ReadOps + AllEntriesEnumOps + SingleEntryEnumOps);

        //public static Stats operator -(Stats first, Stats second)
        //{
        //    return new Stats(first.ReadOps - second.ReadOps);
        //}
    }

    internal struct StatsDelta
    {
        public Stats Initial { get; init; }
        public Stats Final { get; init; }

        public TimeSpan FrameDuration { get; init; }

        public long IOPS => Final.AllOps - Initial.AllOps;
        public long IOPSPerSecond
        {
            get
            {
                if (FrameDuration.TotalMilliseconds < 1)
                {
                    return 0;
                }

                return (long)(IOPS / FrameDuration.TotalSeconds);
            }
        }

        public long ReadOps => Final.ReadOps - Initial.ReadOps;
        public long ReadOpsPerSecond
        {
            get
            {
                if (FrameDuration.TotalMilliseconds < 1)
                {
                    return 0;
                }

                return (long) (ReadOps / FrameDuration.TotalSeconds);
            }
        }

        public long AllEntriesEnumOps => Final.AllEntriesEnumOps - Initial.AllEntriesEnumOps;
        public long AllEntriesEnumOpsPerSecond
        {
            get
            {
                if (FrameDuration.TotalMilliseconds < 1)
                {
                    return 0;
                }

                return (long)(AllEntriesEnumOps / FrameDuration.TotalSeconds);
            }
        }

        public long SingleEntryEnumOps => Final.SingleEntryEnumOps - Initial.SingleEntryEnumOps;
        public long SingleEntryEnumOpsPerSecond
        {
            get
            {
                if (FrameDuration.TotalMilliseconds < 1)
                {
                    return 0;
                }

                return (long)(SingleEntryEnumOps / FrameDuration.TotalSeconds);
            }
        }
    }
}
