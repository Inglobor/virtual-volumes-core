using Microsoft.Extensions.Logging;

using WW.VV.Adapters.Common;
using WW.VV.Api.Configuration;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Api.Factories
{
    /// <summary>
    /// Configurables pertaining to external volume host process.
    /// </summary>
    public partial class SingularVolumeBuilder
    {
        //private Uri? m_HostServerUri;

        //public IVolumeBuilder WithHost(Uri hostAddress)
        //{
        //    m_AdapterType = TargetAdapterType.Remote;
        //    m_HostServerUri = hostAddress;

        //    return this;
        //}

        //private MountConfiguration ToMountConfiguration()
        //{
        //    MountConfiguration configuration = new()
        //    {
        //        Volume = m_VolumeConfiguration,
        //        Host = m_HostConfiguration,
        //        Runtime = m_RuntimeConfiguration,
        //        ContentServer = m_ContentSourceBuilder.Configuration,
        //        Lifetime = m_LifetimeConfiguration,
        //    };

        //    return configuration;
        //}

        //public CsVolumeContextConfiguration VolumeContextConfiguration { get; private set; }
    }
}
