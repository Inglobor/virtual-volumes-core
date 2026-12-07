using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Layers.Perforce.Workspace.Configuration
{
    public class StaticContentSourceDescriptor : ContentSourceDescriptorBase
    {
        public string Server { get; set; }
        public string User { get; set; }
        public string WorkspaceName { get; set; }
        public string Tickets { get; set; }
        public string? TrustFile { get; set; }

        // [JsonConstructor]
        public StaticContentSourceDescriptor()
        {
        }

        public LayoutContentSourceDescriptor ToLayoutContentSourceDescriptor()
        {
            return new()
            {
                Server = Server,
                User = User,
                Tickets = Tickets,
                TrustFile = TrustFile,
                WorkspaceName = WorkspaceName
            };
        }
    }
}
