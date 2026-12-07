using WW.VV.Common;

namespace WW.VV.Adapters.Common
{
    /// <summary>
    /// Represents virtual volume mounted to specific file system location.
    /// </summary>
    public interface IVirtualVolume: IDisposable
    {
        string MountPath { get; }

        delegate void VolumeFailureDelegate(string message);
        event VolumeFailureDelegate Failure;

        IVolume Volume { get; }
    }
}