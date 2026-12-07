using Microsoft.Extensions.Logging;

using System.Text.Json.Serialization.Metadata;
using System.Text.Json.Serialization;
using System.Text.Json;

using WW.VV.Adapters.Common;
using WW.VV.Api.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core.APIs;

namespace WW.VV.Api.Factories
{
    /// <summary>
    /// Factory for individual volumes ~ when it is not expected to construct multiple volumes at the same time and sharing the same resources such as backend storage.
    /// </summary>
    public partial class SingularVolumeBuilder
    {
        public SingularVolumeBuilder()
        {
        }

        protected object? m_Tag;

        internal object? Tag
        {
            get
            {
                return m_Tag;
            }
        }

        public IVolumeBuilder WithTag(object tag)
        {
            m_Tag = tag;

            return this;
        }

        public abstract IVirtualVolume Build();
    }
}