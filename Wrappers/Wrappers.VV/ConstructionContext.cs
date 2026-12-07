using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources;
using WW.VV.Core;
using WW.VV.Core.Stores;
using WW.VV.Layers.Factory;
using WW.VV.Wrappers.Common;

namespace WW.VV.Wrappers.VV;

public class ConstructionContext
{
    public Cache CacheInstance { get; init; }
    public IObjectNameProvider ObjectNameProvider { get; init; }
    public ILocalStore? Store { get; init; }
    public WW.VV.Common.Configuration.Volume Configuration { get; init; }

    public WW.VV.Content.Perforce.ContentServer.Core P4ContentServerCore { get; init; }
    public Content.Perforce.ContentServer.Sources.IContentSourceBuilder ContentSourceBuilder { get; init; }

    public ILogger Logger { get; init; }

    private string? m_StoragePath;

    public ConstructionContext(IObjectNameProvider? objectNameProvider = null, Cache? cache = null, ILocalStore? store = null, WW.VV.Common.Configuration.Volume? configuration = null, ILowLevelContentServer? contentServer = null, ILogger? logger = null, string? storageRootPath = null)
    {
        Logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        if ((store == null) && (storageRootPath == null))
        {
            throw new InvalidOperationException("Storage settings are invalid (neither store instance nor path are defined)");
        }

        CacheInstance = cache ?? new Cache(new WW.VV.Common.Configuration.Cache(), Logger);
        ObjectNameProvider = objectNameProvider ?? ObjectNameProviderFactory.GetObjectNameProvider();
        Store = store ?? WW.VV.Core.Stores.Factory.GetStore(storageRootPath!);
        m_StoragePath = storageRootPath;
        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        P4ContentServerCore = new(contentServer);

        ContentSourceBuilder = new ContentSourceFactory(Logger, null, null, ObjectNameProvider, p4ImageCache: null);
    }

    public Volume BuildVolume()
    {
        P4ServerApiComponent p4ApiComponent = new(Logger);
        VolumeContext server2 = GetVolumeContext(p4ApiComponent);

        using var factory = new LayerFactory(server2);

        factory.RegisterFactory(new WW.VV.Layers.Perforce.Workspace.Factory());

        Volume volume = new(Configuration, ObjectNameProvider, CacheInstance, Store, Logger);

        volume.RegisterComponent(p4ApiComponent);
        volume.RegisterComponent(new VolumeContextComponent(server2, "Test-only obsolete VC"));
        volume.Initialize(Configuration, factory);

        return volume;
    }

    private VolumeContext GetVolumeContext(P4ServerApiComponent p4ApiComponent)
    {
        var vc = new WW.VV.Content.Perforce.ContentServer.VolumeContext(Logger, ObjectNameProvider, server: P4ContentServerCore.GetContentServer(), contentSourceFactory: ContentSourceBuilder, p4Api: p4ApiComponent.Api, settings: new());

        vc.DbgSetPurpose("Test-only obsolete VC");

        return vc;
    }

    public VvApiContentAdapter BuildWrapper(object? tag = null)
    {
        return BuildWrapper(BuildVolume(), tag);
    }
    public VvApiContentAdapter BuildWrapper(Volume volume, object? tag = null)
    {
        P4ServerApiComponent p4ApiComponent = new(Logger);
        VolumeContext server2 = GetVolumeContext(p4ApiComponent);

        volume.RegisterComponent(p4ApiComponent);
        volume.RegisterComponent(new VolumeContextComponent(server2, "Test-only obsolete VC"));

        return new VvApiContentAdapter(volume, ObjectNameProvider, CacheInstance, server2, tag, storagePath: m_StoragePath);
    }
}
