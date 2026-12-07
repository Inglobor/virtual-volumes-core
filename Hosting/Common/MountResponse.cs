namespace WW.VV.Hosting.Common;

public class MountResponse
{
    public string? Token { get; set; }
    public Core.Common.Configuration.MountConfiguration? Configuration { get; set; }
    public bool NonInitialized { get; set; }
}
public class VolumeInfoResponse
{
    public List<VolumeInfo> Infos { get; set; }
    public List<VolumeInfo> NonInitialized { get; set; }
}
public class VolumeInfo
{
    public string Token { get; set; }
    public string MountPath { get; set; }
}
