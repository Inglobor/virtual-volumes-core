using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Layers.Perforce.Workspace.Configuration
{
    public class LayoutContentSourceDescriptor : ContentSourceDescriptorBase
    {
        public string Server { get; set; }
        public string User { get; set; }
        public string WorkspaceName { get; set; }
        public string Tickets { get; set; }
        public string? TrustFile { get; set; }

        /// <summary>
        /// Optional url of P4 metadata proxy service to query the layout from.
        /// </summary>
        public string? ProxyUrl { get; set; }

        /// <summary>
        /// Timeout to impose on P4 MP requests.
        /// </summary>
        public long? ProxyInteropTimeoutInMs { get; set; }

        //// [JsonConstructor]
        //public LayoutContentSourceDescriptor()
        //{
        //}
    }
}
