using Microsoft.Extensions.Logging;

using WW.VV.Adapters.Common;
using WW.VV.Api.Factories;
using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core.APIs;
using WW.VV.Layers.PerforceShelve;

namespace WW.VV.Api
{
    public interface IVolumeBuilder
    {
        WW.VV.Common.Configuration.Volume Configuration { get; }
        
        AdapterConfiguration? AdapterConfiguration { get; set; }

        IVolumeBuilder WithP4Credentials(string serverUrl, string user, string? ticketPath);

        IVolumeBuilder WithIoLogLevel(LogLevel level);
        IVolumeBuilder WithStoreFrameDuration(TimeSpan minimalDuration);
        IVolumeBuilder WithMountPath(string path);
        IVolumeBuilder WithStorageRoot(string storageRoot);

        /// <summary>
        /// Defines storage-specific settings.
        /// </summary>
        /// <param name="storageRoot">Local content storage root.</param>
        /// <param name="createAlways">If set, the store content is re-created on start.</param>
        /// <param name="volumeFreeSpaceThresholdInMb">Minimum disk space in MB on host drive to keep free. If there's less space, volume yields "out of disk space".</param>
        IVolumeBuilder WithStorageSettings(string? storageRoot = null, bool? createAlways = true, ulong? volumeFreeSpaceThresholdInMb = null);

        IVolumeBuilder WithDbgKeepFrameContent();
        IVolumeBuilder WithDbgKeepFrameMeta();

        IVolumeBuilder WithRawAdapter();


        IVolumeBuilder WithTag(object tag);

        IVolumeBuilder WithLayer(Common.Configuration.LayerBase configuration);
        IVolumeBuilder WithP4BackendLayer();
        IVolumeBuilder WithEmptyLocalLayer(string name = "local", string path = "");
        IVolumeBuilder WithPerforceMirrorLayer(string name, string depotPath, uint changelist);
        IVolumeBuilder WithPerforceMirrorLayer(string name, string? localPath, string depotPath, uint changelist, bool readOnly = true);
        IVolumeBuilder WithPerforceMirrorLayerFromStream(string name, string? localPath, string streamName, uint changelist, bool readOnly = true);
        IVolumeBuilder WithPerforceMirrorLayerFromStream(string name, string? localPath, StreamDescriptor descriptor, uint changelist, bool readOnly = true);
        IVolumeBuilder WithPerforceShelveLayer(string name, string? localPath, string depotPath, uint changelist, string tmpStoreRoot, bool readOnly = true, FileTimeStampMode timeStampMode = FileTimeStampMode.Shelve);
        IVolumeBuilder WithPerforceShelveLayerFromStream(string name, string? localPath, StreamDescriptor descriptor, int changelist, string tmpStoreRoot, bool readOnly = true, FileTimeStampMode timeStampMode = FileTimeStampMode.Shelve);
        IVolumeBuilder WithPerforceShelveLayerFromStream(string name, string? localPath, string streamName, int changelist, string tmpStoreRoot, bool readOnly = true, FileTimeStampMode timeStampMode = FileTimeStampMode.Shelve);
        IVolumeBuilder WithLocalMirrorLayer(string name, string? mountPath, string sourcePath);
        IVolumeBuilder WithStaticLayer(WW.VV.Layers.Static.Configuration configuration);
        IVolumeBuilder WithStaticLayer(string name, string? mountPath, WW.VV.Layers.Static.DirectoryCfgNode? root);

        IVolumeBuilder UseContentSource(ContentSourceDescriptorBase contentSource);
        IVolumeBuilder UseSubTreeAtChangeListContentSource(string serverUrl, string userName, string path, ulong changelist);
        IVolumeBuilder UseStreamSizesAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist);
        IVolumeBuilder UseStreamAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist);
        IVolumeBuilder UseSubTreeKeysAtChangeListContentSource(string serverUrl, string userName, string depotPath, ulong changelist, string proxyUrl);
        IVolumeBuilder UseStreamKeysAtChangeListContentSource(string serverUrl, string userName, string streamPath, ulong changelist, string proxyUrl);
        IVolumeBuilder WithServerInformationSource(string server, string user);
        IVolumeBuilder WitMetaDataProxyInformationSource(string server, Uri proxyUrl);
        IVolumeBuilder WithDevContentSource(IContentSource source);
        IVolumeBuilder WithDevContentSource(IRemoteContentSource source);
        IVolumeBuilder UseAllowDeserialize(bool use = true);

        IVolumeBuilder UseRequireCachedContent(bool use = true);

        // TODO: This should be in-proc?
        IVolumeBuilder UseContentRoot(string path);

        // This is in-proc only? Or not really, but would only apply to the "remote" stub for out-proc
        IVolumeBuilder WithLogger(ILogger logger);
        IVolumeBuilder WithLoggerFactory(ILoggerFactory factory);

        IVirtualVolume Build();

        DynamicTypeRegistry TypeRegistry { get; }
    }
}
