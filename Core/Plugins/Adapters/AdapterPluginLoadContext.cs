using System.Reflection;
using System.Runtime.Loader;

namespace WW.VV.Core.Plugins.Adapters;

class AdapterPluginLoadContext : AssemblyLoadContext
{
    private AssemblyDependencyResolver m_Resolver;

    public AdapterPluginLoadContext(string pluginPath)
    {
        m_Resolver = new AssemblyDependencyResolver(pluginPath);
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        string? assemblyPath = m_Resolver.ResolveAssemblyToPath(assemblyName);

        if (assemblyPath != null)
        {
            return LoadFromAssemblyPath(assemblyPath);
        }

        return null;
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        string? libraryPath = m_Resolver.ResolveUnmanagedDllToPath(unmanagedDllName);

        if (libraryPath != null)
        {
            return LoadUnmanagedDllFromPath(libraryPath);
        }

        return IntPtr.Zero;
    }
}