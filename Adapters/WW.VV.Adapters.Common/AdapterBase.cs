using Microsoft.Extensions.Logging;

using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Core.APIs;

namespace WW.VV.Adapters.Common;

/// <summary>
/// Base type for adapters.
/// </summary>
public abstract class AdapterBase
{
}

/// <summary>
/// Base type for adapter-specific resolvers.
/// </summary>
/// <remarks>
/// Resolver is responsible for determining whether adapter identified by given adapter configuration can be instantiated from types known to the resolver, and perform the instantiation. It also supplies dynamic types required for successful deserialization of configuration of corresponding type.
/// </remarks>
public abstract class AdapterResolverBase
{
    public abstract IVirtualVolume? TryCreateVolume(AdapterConfiguration configuration, IAdapterVolume innerVolume, string path, IObjectNameProvider? objectNameProvider, List<IDisposable> hackOwned, ILoggerFactory factory);

    public abstract void RegisterSerializationTypes(DynamicTypeRegistry context);
    public abstract void BindLoadContext(System.Runtime.Loader.AssemblyLoadContext loadContext);
}

/// <summary>
/// Identifier used to find adapter implementation desired by mount request.
/// </summary>
public class AdapterIdentifier : IEquatable<AdapterIdentifier>
{
    // TODO: This should be extensible and should pass through API
    public bool Equals(AdapterIdentifier? other)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Base type for adapter-specific configuration.
/// </summary>
public class AdapterConfiguration
{
    // TODO: This should be extensible and should pass through API

}

public class RawAdapterConfiguration: AdapterConfiguration
{
// TODO: Something here?
}
