using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;

namespace WW.VV.Core
{
    /// <summary>
    /// Factory providing implementations of the object name provider.
    /// </summary>
    public class ObjectNameProviderFactory
    {
        public static IObjectNameProvider GetObjectNameProvider()
        {
            if (System.Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                return new CachedObjectNameProvider(CanonicalizationMode.IgnoreCase);
            }
            else
            {
                return new CachedObjectNameProvider(CanonicalizationMode.NoOp);
                // return new CachedObjectNameProvider(CanonicalizationMode.IgnoreCase);
            }
        }
    }
}