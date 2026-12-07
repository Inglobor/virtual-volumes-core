using Microsoft.Extensions.Logging;

using WW.VV.Adapters.Common;
using WW.VV.Api.Configuration;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core.APIs;

namespace WW.VV.Api.Factories
{
    /// <summary>
    /// Factory for individual volumes ~ when it is not expected to construct multiple volumes at the same time and sharing the same resources such as backend storage.
    /// </summary>
    public partial class SingularVolumeBuilder: IVolumeBuilder
    {
        protected WW.VV.Common.Configuration.Volume m_VolumeConfiguration = new();
        protected WW.VV.Common.Configuration.Host m_HostConfiguration = new();
        protected WW.VV.Common.Configuration.Runtime m_RuntimeConfiguration = new();

        public WW.VV.Common.Configuration.Volume Configuration => m_VolumeConfiguration;

        protected readonly DynamicTypeRegistry m_TypeRegistry = new();

        public DynamicTypeRegistry TypeRegistry => m_TypeRegistry;

        public IVolumeBuilder WithP4Credentials(string serverUrl, string user, string? ticketPath)
        {
            m_VolumeConfiguration.WithPerforceConfiguration(serverUrl, user, ticketPath);

            return this;
        }

        public IVolumeBuilder WithIoLogLevel(LogLevel level)
        {
            m_RuntimeConfiguration.IoLogLevel = level;

            return this;
        }

        public IVolumeBuilder WithStoreFrameDuration(TimeSpan minimalDuration)
        {
            m_VolumeConfiguration.Store.FrameSpan = minimalDuration;

            return this;
        }

        public IVolumeBuilder WithMountPath(string path)
        {
            m_HostConfiguration.MountPath = path;

            return this;
        }

        public IVolumeBuilder WithStorageRoot(string storageRoot)
        {
            m_HostConfiguration.StorageRoot = storageRoot;

            return this;
        }

        /// <summary>
        /// Defines storage-specific settings.
        /// </summary>
        /// <param name="storageRoot">Local content storage root.</param>
        /// <param name="createAlways">If set, the store content is re-created on start.</param>
        /// <param name="volumeFreeSpaceThresholdInMb">Minimum disk space in MB on host drive to keep free. If there's less space, volume yields "out of disk space".</param>
        public IVolumeBuilder WithStorageSettings(string? storageRoot = null, bool? createAlways = true, ulong? volumeFreeSpaceThresholdInMb = null)
        {
            if (storageRoot != null)
            {
                m_HostConfiguration.StorageRoot = storageRoot;
            }

            if (createAlways != null)
            {
                m_HostConfiguration.CreateAlways = createAlways;
            }

            if (volumeFreeSpaceThresholdInMb != null)
            {
                m_HostConfiguration.VolumeFreeSpaceThreshold = volumeFreeSpaceThresholdInMb.Value * 1024 * 1024;
            }

            return this;
        }

        public IVolumeBuilder WithLogger(ILogger logger)
        {
            m_Logger = logger;

            return this;
        }

        public IVolumeBuilder WithLoggerFactory(ILoggerFactory factory)
        {
            m_LoggerFactory = factory;

            return this;
        }

        protected ILogger? m_Logger;
        protected ILoggerFactory? m_LoggerFactory;

        protected ILogger EffectiveLogger => m_Logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
    }
}
