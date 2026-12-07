using WW.VV.Adapters.Common;
using WW.VV.Api.InProc;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources;
using WW.VV.Core;
using WW.VV.Core.Stores;
using WW.VV.Wrappers.VV;

namespace WW.VV.Api.Tests.Factories;

public static class InProcVolumeBuilderExtensions
{
    public static VvApiContentAdapter BuildInternalContentAdapter(this IInProcVolumeBuilder builder)
    {
        InProcVolumeBuilder realBuilder = builder as InProcVolumeBuilder;
        IAdapterVolume volume = realBuilder.BuildVolumeStub(out IContentServer context);

        return new VvApiContentAdapter(volume, builder.ObjectNameProvider, realBuilder.CacheInstance, context, realBuilder.Tag, disposeContentServer: builder.PassP4ContentServerCoreOwnership, disposeCache: realBuilder.PassCacheOwnership, storagePath: (realBuilder.Store is OnDemandStore store) ? store.RootPath : null);
    }
}
