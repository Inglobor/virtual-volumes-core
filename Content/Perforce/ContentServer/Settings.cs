using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace WW.VV.Content.Perforce.ContentServer
{
    public class Settings
    {
        public readonly static Settings Default = new();

        public int DailyStoreMaintenanceOffsetInUtcMinutes { get; set; } = 180;
        public bool DisableFragmentStreaming { get; set; } = false;
    }
}