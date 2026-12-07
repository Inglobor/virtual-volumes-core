using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed.Sources
{
    public class DummyP4FileInfo : IP4FileInfo
    {
        public string Name { get; init; }
        public uint? ID { get; init; }

        public ulong? Length { get; init; }
        public DateTime ChangelistTime { get; init; }
        public DateTime LastWriteTime { get; init; }
        public ulong Revision { get; init; }
        public ulong Changelist { get; init; }

        public bool IsDeleted { get; init; } = false;

        public FileTypeFlags TypeFlags { get; private init; }

        public string ParentDepotPath { get; private init; }

        public string? KeyPath => throw new NotImplementedException();

        public string? KeyVersion => throw new NotImplementedException();

        public DummyP4FileInfo(FileTypeFlags typeFlags, string parentDepotPath)
        {
            TypeFlags = typeFlags;
            ParentDepotPath = parentDepotPath;
        }
    }
}