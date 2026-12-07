using Microsoft.Extensions.Options;
using Microsoft.Win32;

using Serilog.Core;

using System.Runtime.InteropServices;
using System.Text.Json;

using WW.VV.Adapters.Common;
using WW.VV.Api;
using WW.VV.Api.Factories;
using WW.VV.Api.InProc;
using WW.VV.Common;
using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Common.Configuration;
using WW.VV.Core.Services;
using WW.VV.Hosting.Common;
using WW.VV.Hosting.Server.Support;

namespace WW.VV.Hosting.Server.Services.VolumeManagement
{
    /// <summary>
    /// Provides volume management functionality - keeping track of currently mounted volumes.
    /// </summary>
    public class Service : IDisposable, IHostedService, IVolumeManagerService
    {
        private readonly ILogger<Service> m_Logger;
        private readonly ILoggerFactory m_LoggerFactory;
        private bool m_DisposedValue;

        private readonly ServerSettings m_Settings;

        private readonly TickerService m_TickerService;
        private readonly CacheService m_CacheService;

        private ILowLevelContentServer m_ContentServer;
        private ServerApi m_GlobalP4ContentApi;

        private Dictionary<string, VolumeContext> m_Volumes = new();
        private List<PersistentVolumeManifest> m_FailedInitVolumes = new();
        private object VolumeLookupLock => m_Volumes;
        private readonly IServiceProvider m_ServiceProvider;
        private readonly PluginService m_PluginService;

        public Service(ILogger<Service> logger, ILoggerFactory loggerFactory, IOptions<ServerSettings> settings, TickerService tickerService, CacheService cacheService, PluginService pluginService, IServiceProvider serviceProvider)
        {
            m_Logger = logger;
            m_LoggerFactory = loggerFactory;

            m_Settings = settings.Value;
            m_ServiceProvider = serviceProvider;

            WW.VV.Core.Stores.StorageManager.SetKeepResolvedFrames(keepMeta: m_Settings.KeepResolvedFrameMeta, keepContent: m_Settings.KeepResolvedFrameContent);

            m_TickerService = tickerService;
            m_CacheService = cacheService;
            m_PluginService = pluginService;

            m_GlobalP4ContentApi = new(m_Logger);

            if (m_Settings.StoreRoot == null)
            {
                throw new ArgumentException("Store root path not set");
            }

            m_ContentServer = new Content.Perforce.ContentServer.Standard.Server(m_Settings.StoreRoot, m_Logger, ObjectNameProviderFactory.GetObjectNameProvider(), m_GlobalP4ContentApi, new Settings() { DailyStoreMaintenanceOffsetInUtcMinutes = m_Settings.DailyStoreMaintenanceOffsetInUtcMinutes ?? 180, DisableFragmentStreaming = m_Settings.DisableFragmentStreaming });

            // TODO: AllowNodeQueries should be obsolete, replaced by "remote source"

            m_Logger.LogInformation("Created file metadata service for {User}@{Server} (auth: {Tickets})", m_Settings.P4User, m_Settings.P4Server, m_Settings.P4Tickets);

            m_TickerService.Tick += Tick;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    foreach (var volume in m_Volumes)
                    {
                        volume.Value.Dispose();
                    }

                    m_Volumes.Clear();

                    m_TickerService.Tick -= Tick;

                    lock (m_MaintenanceTaskLock)
                    {
                        m_MaintenanceTask?.Wait();
                    }

                    m_ContentServer.Dispose();
                    m_GlobalP4ContentApi.Dispose();
                }

                m_DisposedValue = true;
            }
        }

        public void Dispose()
        {
            m_Logger.LogInformation("Disposing service {Service}", nameof(Service));

            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        private object m_MaintenanceTaskLock = new();
        private Task? m_MaintenanceTask;

        private void Tick()
        {
            lock (m_MaintenanceTaskLock)
            {
                if (m_MaintenanceTask == null)
                {
                    m_MaintenanceTask = Task.Run(DoMaintenance);
                    // m_MaintenanceTask.Start();
                }
            }
        }

        private void DoMaintenance()
        {
            try
            {
                m_Logger.LogTrace("Performing P4 content components maintenance...");

                m_ContentServer.OnBackgroundTasksTick();
                m_GlobalP4ContentApi.PerformMaintenance();
            }
            finally
            {
                lock (m_MaintenanceTaskLock)
                {
                    m_MaintenanceTask = null;
                }
            }
        }

        internal MountResponse? MountVolume(MountRequest request)
        {
            Adapters.Common.IVirtualVolume volume;

            // This could/should generate token and just hook the request up (and store to configuration).
            try
            {
                var builder = InProcVolumeBuilder.FromConfiguration(request.Configuration);

                builder.WithLogger(m_Logger);
                builder.WithLoggerFactory(m_LoggerFactory);

                builder.UseContentServer(m_ContentServer)
                    .WithCache(m_CacheService.Cache);
                builder.UseP4ContentApiService(m_GlobalP4ContentApi);

                if (request.Configuration.ContentServer.EnableP4ImageCache)
                {
                    builder.UseP4ImageCache(m_ServiceProvider.GetRequiredService<ImageCacheService>().Cache);
                }

                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                }
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) || RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                {
                }
                else
                {
                    throw new NotSupportedException($"Current platform is not supported ({RuntimeInformation.RuntimeIdentifier})");
                }

                // PluginService pluginService = m_ServiceProvider.GetRequiredService<PluginService>();
                IAdapterManager adapterManager = m_PluginService.GetAdapterManager();

                builder.UseAdapterManager(adapterManager);

                string key = Guid.NewGuid().ToString();
                
                volume = builder.Build();

                VolumeContext context;

                lock (VolumeLookupLock)
                {
                    context = m_Volumes[key] = new(volume, request.ClientTag, request.Configuration, GetVolumeLifetime(request.Configuration.Lifetime));
                    m_FailedInitVolumes.RemoveAll((manifest) => manifest.ClientTag == request.ClientTag);
                }

                if (context.Lifetime is PermanentVolumeLifetime)
                {
                    // Ensure the volume information is serialized before confirming to client
                    Serialize();
                }

                m_Logger.LogInformation("Established new volume at '{Path}', key '{Key}'", request.Configuration?.Host?.MountPath, key);

                return new() { Token = key };
            }
            catch (Exception error)
            {
                m_Logger.LogError("Failed to create new volume at '{Path}': error '{Error}'", request.Configuration?.Host?.MountPath, error);

                throw;
            }
            finally
            {

            }
        }

        private readonly object m_SerializationLock = new();

        private void Serialize()
        {
            lock (m_SerializationLock)
            {
                VolumeManagerManifest manifest = new();

                lock (VolumeLookupLock)
                {
                    foreach (var volumeEntry in m_Volumes)
                    {
                        if (volumeEntry.Value.Lifetime is PermanentVolumeLifetime)
                        {
                            PersistentVolumeManifest volumeManifest = new(volumeEntry.Key, volumeEntry.Value);

                            manifest.Volumes.Add(volumeManifest);
                        }
                    }

                    foreach (var volumeManifest in m_FailedInitVolumes)
                    {
                        manifest.Volumes.Add(volumeManifest);
                    }
                }

                Directory.CreateDirectory(m_Settings.VolumeManagerRoot);
                File.WriteAllText(GetManifestPath(), JsonSerializer.Serialize(manifest, new JsonSerializerOptions()
                {
                    TypeInfoResolver = JsonDeserializationHelpers.GetTypeResolver(m_ServiceProvider)
                }));
            }
        }

        private string GetManifestPath()
        {
            if (m_Settings.VolumeManagerRoot == null)
            {
                // TODO: Emit error instead etc.
                throw new InvalidOperationException();
            }

            return Path.Combine(m_Settings.VolumeManagerRoot, "manifest.json");
        }

        private void Deserialize() 
        {
            if (File.Exists(GetManifestPath()) == false)
            {
                return;
            }

            VolumeManagerManifest? manifest = JsonSerializer.Deserialize<VolumeManagerManifest>(File.ReadAllText(GetManifestPath()), new JsonSerializerOptions()
            {
                TypeInfoResolver = JsonDeserializationHelpers.GetTypeResolver(m_ServiceProvider)
            });

            if (manifest == null)
            {
                // TODO: Error/fail
                return;
            }

            foreach (var volumeManifest in manifest.Volumes)
            {
                var builder = InProcVolumeBuilder.FromConfiguration(volumeManifest.Configuration);

                builder.WithLogger(m_Logger);
                builder.WithLoggerFactory(m_LoggerFactory);

                builder.UseContentServer(m_ContentServer)
                    .WithCache(m_CacheService.Cache);
                builder.UseP4ContentApiService(m_GlobalP4ContentApi);

                // PluginService pluginService = m_ServiceProvider.GetRequiredService<PluginService>();

                builder.UseAdapterManager(m_PluginService.GetAdapterManager());

                if (volumeManifest.Configuration.ContentServer.EnableP4ImageCache)
                {
                    builder.UseP4ImageCache(m_ServiceProvider.GetRequiredService<ImageCacheService>().Cache);
                }

                IVirtualVolume? volume = null;

                try
                {
                    volume = builder.Build();

                    lock (VolumeLookupLock)
                    {
                        m_Volumes[volumeManifest.Key] = new(volume, volumeManifest.ClientTag, volumeManifest.Configuration, GetVolumeLifetime(volumeManifest.Configuration.Lifetime));
                    }
                }
                catch (Exception ex)
                {
                    volume?.Dispose();

                    lock (VolumeLookupLock)
                    {
                        m_FailedInitVolumes.Add(volumeManifest);
                    }

                    m_Logger.LogError("Could not deserialize volume {Key} ({Root}): {Exception}", volumeManifest.Key, volumeManifest.Configuration?.Host?.MountPath, ex);
                }
            }
        }

        private IVolumeLifetime GetVolumeLifetime(Lifetime lifetime)
        {
            if (lifetime.Mode != VolumeLifetimeMode.Permanent)
            {
                return new TransientVolumeLifetime(new TimeService(), lifetime.TransientIdleTimeout);
            }
            else
            {
                return new PermanentVolumeLifetime();
            }

        }

        private readonly Lock m_Lock = new();
        private Task? m_DeserializationTask;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            m_Logger.LogInformation("StartAsync");

            // TODO: I should deserialize here into memory and _then_ do "initialize pending volumes" when plugins are available
            
            if (m_PluginService.RegisterForPluginChangeNotification(HandlePluginsChanged) == PluginService.PluginsInitialized.Yes)
            {
                // Plugins are initialized already, don't expect the notification to fire
                HandlePluginsChanged();
            }

            return Task.CompletedTask;
        }

        private void HandlePluginsChanged()
        {
            lock (m_Lock)
            {
                if (m_DeserializationTask == null)
                {
                    m_DeserializationTask = DeserializeAsync(CancellationToken.None);
                }
            }
        }

        private Task DeserializeAsync(CancellationToken token)
        {
            Deserialize();

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            m_PluginService.UnregisterFromPluginChangeNotification(HandlePluginsChanged);

            return Task.CompletedTask;
        }

#pragma warning disable CS1998 // Async method lacks 'await' operators and will run synchronously
        internal async Task<ApiReturnValue?> UnmountVolumeAsync(UnmountRequest request)
#pragma warning restore CS1998 // Async method lacks 'await' operators and will run synchronously
        {
            if (request == null || request.Token == null)
            {
                return new ApiReturnValue() { Result = false, Message = "Invalid request" };
            }

            VolumeContext? volume = null;

            lock (VolumeLookupLock)
            {
                m_Volumes.TryGetValue(request.Token, out volume);
                m_Volumes.Remove(request.Token);

                m_FailedInitVolumes.RemoveAll((manifest) => manifest.Key == request.Token);
            }

            if (volume == null)
            {
                return new ApiReturnValue() { Result = false, Message = "Not found" };
            }

            volume.Dispose();

            Serialize();

            return new ApiReturnValue() { Result = true };
        }

#pragma warning disable CS1998 // Async method lacks 'await' operators and will run synchronously
        internal async Task<ApiReturnValue?> UnmountVolumesAsync()
#pragma warning restore CS1998 // Async method lacks 'await' operators and will run synchronously
        {
            List<string> tokens;

            lock (VolumeLookupLock)
            {
                tokens = m_Volumes.Keys.ToList();
                m_FailedInitVolumes.Clear();
            }

            foreach (string token in tokens)
            {
                VolumeContext? volume = null;

                lock (VolumeLookupLock)
                {
                    m_Volumes.TryGetValue(token, out volume);
                    m_Volumes.Remove(token);
                }

                if (volume == null)
                {
                    return new ApiReturnValue() { Result = false, Message = "Not found" };
                }

                // TODO: This should not be naked volume but volume ctx, and I should try initiate the unmount here.

                volume.Dispose();
            }

            Serialize();

            return new ApiReturnValue() { Result = true };
        }

#warning TODO: This has to return lease/shared ptr to context, not the underlying volume just-like-that
        public IVolume? GetVolume(string token)
        {
            VolumeContext? volume = null;

            lock (VolumeLookupLock)
            {
                m_Volumes.TryGetValue(token, out volume);
            }

            return volume?.Volume;
        }

        internal MountResponse? GetVolumeByTag(string clientTag)
        {
            lock (VolumeLookupLock)
            {
                foreach (var pair in m_Volumes)
                {
                    if (string.Equals(clientTag, pair.Value.Tag))
                    {
                        return new() { Token = pair.Key, Configuration = pair.Value.Configuration };
                    }
                }

                foreach (var manifest in m_FailedInitVolumes)
                {
                    if (string.Equals(clientTag, manifest.ClientTag))
                    {
                        return new() { Token = manifest.Key, Configuration = manifest.Configuration, NonInitialized = true };
                    }
                }
            }

            return null;
        }

        internal VolumeInfoResponse GetVolumes()
        {
            lock (VolumeLookupLock)
            {
                return new() { Infos = m_Volumes.Values.Select(volume => volume.GetInfo()).ToList(), NonInitialized = m_FailedInitVolumes.Select(volume => volume.GetInfo()).ToList() };
            }
        }
    }

    interface IVolumeLifetime
    {
        bool IsAlive();
        void NotifyUsage();
    }

    interface ITimeService
    {
        DateTime GetCurrentUtcTime();
    }

    class TimeService : ITimeService
    {
        public DateTime GetCurrentUtcTime()
        {
            return DateTime.UtcNow;
        }
    }

    class TransientVolumeLifetime : IVolumeLifetime
    {
        private readonly ITimeService m_TimeService;
        private readonly TimeSpan m_UsageTimeout;

        private DateTime m_ExpirationTime;

        public TransientVolumeLifetime(ITimeService timeService, TimeSpan usageTimeout)
        {
            m_TimeService = timeService;
            m_UsageTimeout = usageTimeout;

            NotifyUsage();
        }

        public bool IsAlive()
        {
            return (m_TimeService.GetCurrentUtcTime() < m_ExpirationTime);
        }

        public void NotifyUsage()
        {
            m_ExpirationTime = m_TimeService.GetCurrentUtcTime().Add(m_UsageTimeout);
        }
    }
    class PermanentVolumeLifetime : IVolumeLifetime
    {
        public PermanentVolumeLifetime()
        {
            NotifyUsage();
        }

        public bool IsAlive()
        {
            return true;
        }

        public void NotifyUsage()
        {
        }
    }

    public class PersistentVolumeManifest
    {
        public PersistentVolumeManifest()
        {
        }

        internal PersistentVolumeManifest(string key, VolumeContext context)
        {
            Key = key;
            ClientTag = context.Tag;
            Configuration = context.Configuration;
        }

        public string Key { get; set; }
        public string? ClientTag { get; set; }

        public MountConfiguration Configuration { get; set; }

        internal VolumeInfo GetInfo()
        {
            return new()
            {
                MountPath = Configuration.Host.MountPath,
                Token = null
            };
        }
    }

    public class VolumeManagerManifest
    {
        public List<PersistentVolumeManifest> Volumes { get; set; } = new();
    }
}
