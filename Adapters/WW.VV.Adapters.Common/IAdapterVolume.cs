using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;
using WW.VV.Core.APIs;

namespace WW.VV.Adapters.Common
{
    /// <summary>
    /// Volume functionality as exposed to an adapter.
    /// </summary>
    public interface IAdapterVolume
    {
        string Label { get; }
        ILogger Logger { get; }

        //bool UseCache { get; }
        //uint MaximumCacheSize { get; }
        //string StorePath { get; }
        IObjectNameProvider ObjectNameProvider { get; }

        bool GetFreeDiskSpace(out ulong freeDiskSpace);

        IVolumeObjectAccessor? GetVolumeObjectAccessor(CanonicObjectPath path, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, ref VOAQueryResult queryResult, IIoRequestContext? context = null);

        IIoRequestContext CreateIRequestContext();
        CanonicObjectName GetCanonicObjectName(string name);
        ObjectName GetObjectName(string name);
        WW.VV.Common.Configuration.Volume GetVolumeConfiguration();
    }
}