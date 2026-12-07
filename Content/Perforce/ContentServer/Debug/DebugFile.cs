namespace WW.VV.Content.Perforce.ContentServer.Debug
{
    public class DebugFile
    {
        public string Path { get; init; }
        public ulong Size => (uint)(Content?.Length ?? 0);
        public byte[]? Content { get; init; }
        public bool? IsDeleted { get; init; }
        public bool OnDemandSize { get; init; }

        public uint Revision { get; init; }

        public DebugFile(string path, uint revision, byte[]? content = null, bool? isDeleted = null, bool onDemandSize = false)
        {
            Path = path;
            Revision = revision;
            Content = content;
            IsDeleted = isDeleted.GetValueOrDefault(false);
            OnDemandSize = onDemandSize;
        }
    }

}