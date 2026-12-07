using Microsoft.Extensions.Logging;

using WW.VV.Adapters.Common;
using WW.VV.Common.Paths;

namespace WW.VV.Adapters.Common;


public interface IAdapterManager
{
    IVirtualVolume? TryGetVolume(AdapterConfiguration configuration, IAdapterVolume innerVolume, string path, IObjectNameProvider? objectNameProvider, List<IDisposable> hackOwnedDisposables, ILoggerFactory? loggerFactory);

    void RegisterAdapter(AdapterResolverBase adapterResolver);
}
