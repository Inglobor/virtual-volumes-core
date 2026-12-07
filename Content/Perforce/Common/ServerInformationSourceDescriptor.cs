using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Text.Json;

using WW.VV.Common.Cache2;
using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Common
{
    public class ServerInformationSourceDescriptor : RemoteContentSourceDescriptorBase
    {
        public string Server { get; set; }
        public string User { get; set; }
    }

    public class MetaDataProxyInformationSourceDescriptor : RemoteContentSourceDescriptorBase
    {
        public string Server { get; set; }
        public Uri ProxyUri { get; set; }
    }
}
