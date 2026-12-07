using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common.Cache2;

namespace WW.VV.Common.Configuration
{
    /// <summary>
    /// Host-oriented configurables of a volume.
    /// </summary>
    public class Host
    {
        public string MountPath { get; set; } = string.Empty;
        public string? StorageRoot { get; set; }

        /// <summary>
        /// If set, storage is going to be recreated from scratch when mounting.
        /// </summary>
        public bool? CreateAlways { get; set; }

        /// <summary>
        /// Amount of disk space on host volume before the virtual volume should begin reporting out-of-disk-space.
        /// </summary>
        public ulong? VolumeFreeSpaceThreshold { get; set; }
    }

    /// <summary>
    /// Runtime-oriented configurables.
    /// </summary>
    public class Runtime
    {
        public LogLevel? IoLogLevel { get; set; }
        public bool KeepResolvedFrameContent { get; set; }
        public bool KeepResolvedFrameMeta { get; set; }

        public void WithIoLogLevel(LogLevel level)
        {
            IoLogLevel = level;
        }
    }

    public enum VolumeLifetimeMode
    {
        None = 0,
        Transient,
        Permanent
    }

    /// <summary>
    /// Volume lifetime configurables.
    /// </summary>
    public class Lifetime
    {
        /// <summary>
        /// Volume lifetime mode.
        /// </summary>
        public VolumeLifetimeMode Mode { get; set; }

        /// <summary>
        /// Volume management timeout to apply for transient volumes. Transient volume needs to be kept alive by API ping operations.
        /// </summary>
        /// <remarks>
        /// Note that server may impose specific min/max limits for the timeout supplied.
        /// </remarks>
        public TimeSpan TransientIdleTimeout { get; set; }

        // public bool IsTransient => (Mode == VolumeLifetimeMode.Transient);
        // public bool IsTransient => (Mode == VolumeLifetimeMode.Transient);

        public Lifetime WithTransientLifetime(TimeSpan idleTimeout)
        {
            Mode = VolumeLifetimeMode.Transient;
            TransientIdleTimeout = idleTimeout;

            return this;
        }

        public Lifetime WithPermanentLifetime()
        {
            Mode = VolumeLifetimeMode.Permanent;
            TransientIdleTimeout = TimeSpan.Zero;

            return this;
        }
    }


    // TODO: This should be in CS-specific space
    public class CsVolumeContextConfiguration
    {
        public bool AllowDeserialize { get; set;}

        public List<ContentSourceDescriptorBase> ContentSources { get; set; } = new();
        public List<RemoteContentSourceDescriptorBase> RemoteSources { get; set; } = new();

        public string? ContentRoot { get; set; }
        public bool RequireCachedContent { get; set; }

        public bool EnableP4ImageCache { get; set; } = true;
    }

    public abstract class ContentSourceDescriptorBase
    {
        public string? Name { get; set; }

        public bool Serializable { get; set; }

        /// <summary>
        /// Json constructor.
        /// </summary>
        [System.Text.Json.Serialization.JsonConstructor]
        public ContentSourceDescriptorBase()
        {
        }
    }

    public abstract class RemoteContentSourceDescriptorBase
    {
    }
}
