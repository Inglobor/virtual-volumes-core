using WW.Common;

namespace WW.VV.Content.Perforce.Common
{
    public class StreamRemappedEntry
    {
        public StreamRemappedEntryType Type { get; init; }

        /// <summary>
        /// The path the content was to be mapped to originally.
        /// </summary>
        public string OriginalPathPattern { get; init; }
        /// <summary>
        /// The path the content is to be mapped to actually.
        /// </summary>
        public string? RemappedPathPattern { get; init; }

        public StreamRemappedEntry(StreamRemappedEntryType type, string originalPath, string? remapedPath)
        {
            Type = type;

            OriginalPathPattern = originalPath;
            RemappedPathPattern = remapedPath;
        }

        private StreamRemappedEntry()
        {
        }

        public static StreamRemappedEntry Parse(string pattern)
        {
            List<string> ranges = new();

            if ((pattern.BalancedSplit(new[] { ' ' }, '"', null, null, ranges) == false) || (ranges.Count < 2))
            {
                return new StreamRemappedEntry(StreamRemappedEntryType.Unknown, pattern, null);
            }

            // TODO: Some sort of validation?


            return new StreamRemappedEntry(StreamRemappedEntryType.Default, ranges[0], ranges[1]);
        }

        public override string ToString()
        {
            return $"{Type} {OriginalPathPattern} {RemappedPathPattern}";
        }

        public bool IsSupported()
        {
            return (Type != StreamRemappedEntryType.Unknown);
        }

        internal StreamRemappedEntry Clone()
        {
            return new()
            {
                Type = Type,
                OriginalPathPattern = OriginalPathPattern,
                RemappedPathPattern = RemappedPathPattern,
            };
        }
    }
}
