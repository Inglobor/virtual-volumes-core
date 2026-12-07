using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;

using WW.VV.Adapters.Common;
using WW.VV.Core.APIs;
using WW.VV.Hosting.Server.Support;

namespace WW.VV.Hosting.Server.Services
{
    public class PluginService : IDisposable, IAsyncDisposable, IHostedService
    {
        private readonly ILogger m_Logger;

        private readonly Core.Plugins.Adapters.Manager m_AdapterPluginManager;
        private readonly IOptionsMonitorCache<JsonOptions> m_OptionsCache;

        public delegate void PluginsChangedDelegate();
        private event PluginsChangedDelegate PluginsChanged;

        public PluginService(ILogger<PluginService> logger, ILoggerFactory loggerFactory, IOptions<ServerSettings> settings, IOptionsMonitorCache<JsonOptions> optionsCache)
        {
            m_Logger = logger;
            m_OptionsCache = optionsCache;

            //if (string.IsNullOrWhiteSpace(settings.Value.AdapterPluginRootPath))
            //{
            //    throw new 
            //}

            m_AdapterPluginManager = new(loggerFactory.CreateLogger<Core.Plugins.Adapters.Manager>(), settings.Value.AdapterPluginRootPath ?? String.Empty);
        }

        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects)
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~ResourceManager()
        // {
        //     // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        //     Dispose(disposing: false);
        // }

        public void Dispose()
        {
            m_Logger.LogInformation("Disposing '{Name}'", nameof(TickerService));

            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);

            return default;
        }

        private readonly Lock m_Lock = new();
        private Task<bool>? m_AdapterRefreshTask;

        /// <summary>
        /// If set the underlying scan completed initial pass so any plugins available at startup time are registered already.
        /// </summary>
        private bool m_InitialRefreshDone = false;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            m_Logger.LogInformation("StartAsync");

            m_AdapterRefreshTask = RefreshPluginsAsync(cancellationToken);

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            m_Logger.LogInformation("StopAsync");

            return Task.CompletedTask;
        }

        internal IAdapterManager GetAdapterManager()
        {
            bool _ = m_AdapterRefreshTask?.Result ?? true;

            return m_AdapterPluginManager;
        }

        internal void RegisterDynamicTypes(DynamicTypeRegistry registry)
        {
            m_AdapterPluginManager.RegisterPluginTypes(registry);
        }

        internal void OnPluginsChanged()
        {
            m_OptionsCache.Clear();
        }

        private async Task<bool> RefreshPluginsAsync(CancellationToken cancellationToken)
        {
            bool result = await m_AdapterPluginManager.RefreshLoadedPluginsAsync(cancellationToken);

            OnPluginsChanged();

            lock (m_Lock)
            {
                m_InitialRefreshDone = true;
            }

            PluginsChanged?.Invoke();

            return result;
        }

        public enum PluginsInitialized
        {
            Yes,
            No
        }

        public PluginsInitialized RegisterForPluginChangeNotification(PluginsChangedDelegate handler)
        {
            PluginsChanged += handler;

            lock (m_Lock)
            {
                return m_InitialRefreshDone ? PluginsInitialized.Yes : PluginsInitialized.No;
            }
        }

        public void UnregisterFromPluginChangeNotification(PluginsChangedDelegate handler)
        {
            PluginsChanged -= handler;
        }
    }
}

public class DynamicJsonTypeResolver : IJsonTypeInfoResolver
{
    private IJsonTypeInfoResolver m_Resolver;

    public DynamicJsonTypeResolver(IServiceProvider serviceProvider)
    {
        m_Resolver = JsonTypeInfoResolver.Combine(JsonDeserializationHelpers.GetTypeResolver(serviceProvider), new DefaultJsonTypeInfoResolver());
    }

    public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options)
    {
        return m_Resolver.GetTypeInfo(type, options);
    }
}

public class ConfigureJsonOptions : IConfigureOptions<JsonOptions>
{
    private readonly IServiceProvider m_ServiceProvider;

    public ConfigureJsonOptions(IServiceProvider serviceProvider)
    {
        m_ServiceProvider = serviceProvider;
    }

    public void Configure(JsonOptions options)
    {
        options.JsonSerializerOptions.TypeInfoResolver = new DynamicJsonTypeResolver(m_ServiceProvider);
    }
}