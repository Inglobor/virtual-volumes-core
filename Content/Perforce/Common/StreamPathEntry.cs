using WW.Common;

namespace WW.VV.Content.Perforce.Common
{
    public class StreamPathEntry
    {
        public StreamPathEntryType Type { get; init; }
        public string LocalPattern { get; init; }
        public string? RemotePattern { get; init; }

        public StreamPathEntry(StreamPathEntryType type, string localPattern, string? remotePattern)
        {
            Type = type;
            LocalPattern = localPattern;
            RemotePattern = remotePattern;
        }

        private StreamPathEntry()
        {
        }

        public static StreamPathEntry Parse(string pattern)
        {
            List<string> ranges = new();

            if ((pattern.BalancedSplit(new[] { ' ' }, '"', null, null, ranges) == false) || (ranges.Count < 2))
            {
                return new StreamPathEntry(StreamPathEntryType.Unknown, pattern, null);
            }

            switch (ranges[0])
            {
                case "share":
                    {
                        if (ranges.Count != 2)
                        {
                            return new StreamPathEntry(StreamPathEntryType.Unknown, pattern, null);
                        }
                        else
                        {
                            return new StreamPathEntry(StreamPathEntryType.Share, ranges[1], null);
                        }
                    }

                case "isolate":
                    {
                        if (ranges.Count != 2)
                        {
                            return new StreamPathEntry(StreamPathEntryType.Unknown, pattern, null);
                        }
                        else
                        {
                            return new StreamPathEntry(StreamPathEntryType.Isolate, ranges[1], null);
                        }
                    }

                case "exclude":
                    {
                        if (ranges.Count != 2)
                        {
                            return new StreamPathEntry(StreamPathEntryType.Unknown, pattern, null);
                        }
                        else
                        {
                            return new StreamPathEntry(StreamPathEntryType.Exclude, ranges[1], null);
                        }
                    }

                case "import":
                case "import+":
                    {
                        if (ranges.Count == 3)
                        {
                            return new StreamPathEntry(StreamPathEntryType.Include, ranges[1], ranges[2]);
                        }
                        else
                        {
                            return new StreamPathEntry(StreamPathEntryType.Unknown, pattern, null);
                        }
                    }

                default:
                    return new StreamPathEntry(StreamPathEntryType.Unknown, pattern, null);
            }
        }

        public override string ToString()
        {
            if (RemotePattern == null)
            {
                return $"{Type} {LocalPattern}";
            }
            else
            {
                return $"{Type} {LocalPattern} {RemotePattern}";
            }
        }

        internal bool IsSupported()
        {
            return (Type != StreamPathEntryType.Unknown);
        }

        internal StreamPathEntry Clone()
        {
            return new()
            {
                Type = Type,
                LocalPattern = LocalPattern,
                RemotePattern = RemotePattern,
            };
        }
    }
}
