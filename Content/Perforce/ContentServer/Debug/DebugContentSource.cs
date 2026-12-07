using Microsoft.Extensions.Logging;

using System.Runtime.CompilerServices;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer.Standard;

namespace WW.VV.Content.Perforce.ContentServer.Debug
{
    public class DebugContentSource : IStructuralContentSource, IFileInfoContentSource
    {
        public DebugContentSource(DebugContentServer source, string serverAndPort)
        {
            ServerAndPort = serverAndPort;

            m_Source = source;
        }

        public string ServerAndPort { get; init; }

        public string? Root => null;
        private DebugContentServer m_Source;
        private bool disposedValue;

        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.StructuralInformation;

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, out IP4FileInfo? node)
        {
            return m_Source.GetNode(context, depotPath, changelist, out node);
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, List<IP4FileSystemObjectInfo> objects)
        {
            if (m_Source.GetNode(context, depotPath, changelist, out DebugContentServer.DebugCSNodeInfo? node) == false)
            {
                return false;
            }

            node?.CollectObjects(objects, Root, logger);

            return true;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                }

                disposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}