using Microsoft.Extensions.Logging;

using System.Reflection;
using System.Runtime.Loader;

using WW.VV.Adapters.Common;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Core.APIs;

namespace WW.VV.Core.Plugins.Adapters;

public class Manager : IAdapterManager
{
    private readonly ILogger m_Logger;
    private readonly string m_AdapterPluginRootPath;

    private List<AdapterContext> m_DiscoveredAdapterPlugins = [];
    private List<AdapterContext> m_RegisteredAdapterPlugins = [];
    private List<AdapterContext> m_AllAdapterPlugins = [];

    private readonly Lock m_PluginLock = new();

    public Manager(ILogger<Manager> logger, string adapterPluginRootPath)
    {
        m_Logger = logger;

        m_AdapterPluginRootPath = adapterPluginRootPath;
    }

    //private string GetAdapterPluginsPath()
    //{
    //    throw new NotImplementedException();
    //}

    public async Task<bool> RefreshLoadedPluginsAsync(CancellationToken cancellationToken)
    {
        if (Directory.Exists(m_AdapterPluginRootPath) == false)
        {
            m_Logger.LogWarning("Adapter plugin folder {Path} does not exist", m_AdapterPluginRootPath);

            return true;
        }

        string[] folders = Directory.GetDirectories(m_AdapterPluginRootPath);
        List<AdapterContext> adapterContexts = [];

        foreach (string folder in folders)
        {
            AdapterContext? adapterContext = await TryLoadPluginAsync(folder, cancellationToken);

            if (adapterContext == null)
            {
                continue;
            }

            adapterContexts.Add(adapterContext);
        }

        lock (m_PluginLock)
        {
            m_DiscoveredAdapterPlugins = adapterContexts;
            m_AllAdapterPlugins = adapterContexts.Concat(m_RegisteredAdapterPlugins).ToList();
        }

        return true;
    }

    private async Task<AdapterContext?> TryLoadPluginAsync(string fullFolderPath, CancellationToken cancellationToken)
    {
        m_Logger.LogInformation("Attempting to load adapter plugin from path '{Path}'...", fullFolderPath);

        AdapterContext context = LoadPlugin(fullFolderPath);

        if (context.Resolvers.Count == 0)
        {
            m_Logger.LogWarning("Could not find any valid adapter resolvers in adapter plugin folder '{Path}', skipping", fullFolderPath);

            return null;
        }

        return context;
    }

    private AdapterContext LoadPlugin(string pluginFolderPath)
    {
        AdapterContext context = new();

        foreach (string filePath in Directory.GetFiles(pluginFolderPath, "*.dll", SearchOption.TopDirectoryOnly))
        {
            try
            {
                AdapterPluginLoadContext loadContext = new(filePath);
                Assembly assembly = loadContext.LoadFromAssemblyName(new(Path.GetFileNameWithoutExtension(filePath)));

                if (assembly == null)
                {
                    m_Logger.LogWarning("Could not load assembly from {Path}", filePath);

                    continue;
                }

                foreach (Type type in assembly.GetTypes().Where(t => typeof(AdapterResolverBase).IsAssignableFrom(t)))
                {
                    m_Logger.LogInformation("Found adapter resolver type {Type} in assembly loaded from path {Path}", type.FullName, filePath);

                    if (type.IsSealed == false)
                    {
                        m_Logger.LogWarning("Disregarding adapter resolver type {Type} from assembly loaded from path {Path} as it's not sealed", type.FullName, filePath);

                        continue;
                    }

                    if (Activator.CreateInstance(type) is not AdapterResolverBase resolver)
                    {
                        m_Logger.LogWarning("Disregarding adapter resolver type {Type} from assembly loaded from path {Path} as it could not be activated", type.FullName, filePath);

                        continue;
                    }

                    resolver.BindLoadContext(loadContext);
                    context.Resolvers.Add(new(resolver));
                }
            }
            catch (Exception exception)
            {
                m_Logger.LogWarning("Failed to load assembly from {Path}: {Exception}", filePath, exception);
            }
        }

        return context;
    }

    public AdapterBase? TryGetAdapter(AdapterConfiguration configuration, object activationArgsStub)
    {
        // TODO: Try matching loaded adapters based on configuration (identifier, adapter-specific params such as match quality)

        throw new NotImplementedException();
    }

    private List<AdapterContext> GetAdapterContexts()
    {
        lock (m_PluginLock)
        {
            return m_AllAdapterPlugins;
        }
    }

    public IVirtualVolume? TryGetVolume(AdapterConfiguration configuration, IAdapterVolume innerVolume, string path, IObjectNameProvider? objectNameProvider, List<IDisposable> hackOwnedDisposables, ILoggerFactory? loggerFactory)
    {
        foreach (AdapterContext context in GetAdapterContexts())
        {
            IVirtualVolume? volume = context.TryCreateVolume(configuration, innerVolume, path, objectNameProvider, hackOwnedDisposables, loggerFactory);

            if (volume != null)
            {
                return volume;
            }
        }

        return null;
    }

    public void RegisterAdapter(AdapterResolverBase adapterResolver)
    {
        AdapterContext context = new()
        {
            Resolvers = [new(adapterResolver)]
        };

        adapterResolver.BindLoadContext(AssemblyLoadContext.Default);

        lock (m_PluginLock)
        {
            m_RegisteredAdapterPlugins.Add(context);
            m_AllAdapterPlugins = m_DiscoveredAdapterPlugins.Concat(m_RegisteredAdapterPlugins).ToList();
        }
    }

    public void RegisterPluginTypes(DynamicTypeRegistry registry)
    {
        foreach (AdapterContext context in GetAdapterContexts())
        {
            try
            {
                context.RegisterDynamicTypes(registry);
            }
            catch (Exception exception)
            {
                m_Logger.LogError("Failed to load types from context: {Exception}", exception);
            }
        }
    }
}

class AdapterResolverContext
{
    public AdapterResolverBase Resolver { get; init; }

    public AdapterResolverContext(AdapterResolverBase resolver)
    {
        this.Resolver = resolver;
    }

    internal IVirtualVolume? TryCreateVolume(AdapterConfiguration configuration, IAdapterVolume innerVolume, string path, IObjectNameProvider? objectNameProvider, List<IDisposable> hackOwnedDisposables, ILoggerFactory? loggerFactory)
    {
        try
        {
            return Resolver.TryCreateVolume(configuration, innerVolume, path, objectNameProvider, hackOwnedDisposables, loggerFactory);
        }
        catch (Exception exception)
        {
            return null;
        }
    }
}

class AdapterContext
{
    public List<AdapterResolverContext> Resolvers { get; init; } = [];

    internal void RegisterDynamicTypes(DynamicTypeRegistry registry)
    {
        foreach (AdapterResolverContext context in Resolvers)
        {
            context.Resolver.RegisterSerializationTypes(registry);
        }
    }

    internal IVirtualVolume? TryCreateVolume(AdapterConfiguration configuration, IAdapterVolume innerVolume, string path, IObjectNameProvider? objectNameProvider, List<IDisposable> hackOwnedDisposables, ILoggerFactory? loggerFactory)
    {
        foreach (AdapterResolverContext context in Resolvers)
        {
            IVirtualVolume? volume = context.TryCreateVolume(configuration, innerVolume, path, objectNameProvider, hackOwnedDisposables, loggerFactory);

            if (volume != null)
            {
                return volume;
            }
        }

        return null;
    }
}
