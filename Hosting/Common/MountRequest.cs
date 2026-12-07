using WW.VV.Core.Common.Configuration;

namespace WW.VV.Hosting.Common
{
    public class MountRequest
    {
        public string? ClientTag { get; set; }
        public MountConfiguration? Configuration { get; set; }
    }
}
