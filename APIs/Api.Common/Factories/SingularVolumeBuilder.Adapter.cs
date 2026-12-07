using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System.Text.Json.Serialization.Metadata;

using WW.VV.Adapters.Common;
using WW.VV.Common.Serialization.Json;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core.APIs;

namespace WW.VV.Api.Factories
{
    /// <summary>
    /// Factory for individual volumes ~ when it is not expected to construct multiple volumes at the same time and sharing the same resources such as backend storage.
    /// </summary>
    abstract partial class SingularVolumeBuilder
    {
        // TODO: Public sucks, I should ideally have just something like "UseAdapterConfiguration()"..?
        public AdapterConfiguration? AdapterConfiguration { get; set; }

        public IVolumeBuilder WithRawAdapter()
        {
            AdapterConfiguration = new RawAdapterConfiguration();

            return this;
        }
    }
}