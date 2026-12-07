namespace WW.VV.Hosting.Server
{
#warning TODO: Dubious!
    public class ServerSettings
    {
        public string? P4Server { get; set; }
        public string? P4User { get; set; }
        public string? P4Tickets { get; set; }

        public string? StoreRoot { get; set; }
        public int? DailyStoreMaintenanceOffsetInUtcMinutes { get; set; } = 180;
        public bool DisableFragmentStreaming { get; set; } = false;

        public string? VolumeManagerRoot { get; set; }
        public bool KeepResolvedFrameMeta { get; set; }
        public bool KeepResolvedFrameContent { get; set; }
        public string? P4ImageCacheRoot { get; set; }

        public string? AdapterPluginRootPath { get; set; }
    }
}
