namespace WW.VV.Content.Perforce.Common
{
    public class StreamIgnoredEntry
    {
        public StreamIgnoredEntryType Type { get; init; }
        public string LocalPattern { get; init; }
        //public string? RemotePattern { get; init; }

        public StreamIgnoredEntry(StreamIgnoredEntryType type, string localPattern/*, string? remotePattern*/)
        {
            Type = type;
            LocalPattern = localPattern;
        }

        private StreamIgnoredEntry()
        {
        }

        public static StreamIgnoredEntry Parse(string pattern)
        {
            //return new StreamIgnoredEntry(StreamIgnoredEntryType.Unknown, pattern);

            // Split based on slashes - '/'. Then expect either fixed pattern _or_ wildcard (...) or a combination - '...X'
            string[] ranges = pattern.Split("/", StringSplitOptions.RemoveEmptyEntries);

            return new StreamIgnoredEntry(StreamIgnoredEntryType.Default, pattern);
        }

        public override string ToString()
        {
            return $"{Type} {LocalPattern}";
        }

        internal bool IsSupported()
        {
            return (Type != StreamIgnoredEntryType.Unknown);
        }

        internal StreamIgnoredEntry Clone()
        {
            return new()
            {
                Type = Type,
                LocalPattern = LocalPattern,
            };
        }
    }
}
