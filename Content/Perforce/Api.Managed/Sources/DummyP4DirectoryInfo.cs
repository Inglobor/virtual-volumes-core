using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed.Sources
{
    public class DummyP4DirectoryInfo : IP4DirectoryInfo
    {
        public string Name { get; init; }
        public uint? ID { get; init; }

        // TODO: This is useless here at the moment
        public DateTime CreationTime { get; init; }
        public DateTime LastWriteTime { get; init; }
        public string? ExplicitDepotPath { get; set; }
    }
}