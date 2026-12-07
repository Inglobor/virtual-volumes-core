using Microsoft.Extensions.Logging;

using Perforce.P4;

using System.Text.Json;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Monolithic
{
    /// <summary>
    /// Represents content of a P4 hierarchy at specific changelist.
    /// </summary>
    public partial class Source : IFileInfoContentSource
    {
        private string m_ServerUrl;
        private ulong m_Changelist;
        private string m_RootPath;

        private RuntimeDirectoryNode m_Content;

        private Source(string serverUrl, ulong changelist, string rootPath)
        {
            m_ServerUrl = serverUrl;
            m_Changelist = changelist;
            m_RootPath = rootPath;
        }

        internal Source(string serverUrl, ulong changelist, string rootPath, RuntimeDirectoryNode content)
        {
            m_ServerUrl = serverUrl;
            m_Changelist = changelist;
            m_RootPath = rootPath;

            m_Content = content;

            // TODO: Validate the path
            //m_RootPath = PerforcePath.DirectoryPathWithSlash(rootPath);
        }

        public SourceDescriptor ToDescriptor()
        {
            return new SourceDescriptor()
            {
                ServerUrl = m_ServerUrl,
                Changelist = m_Changelist,
                RootPath = m_RootPath,
                Content = m_Content?.ToDescriptor(new())
            };
        }

        public (Fragmented.SourceDescriptor, List<FragmentDescriptor>?) ToDescriptor2()
        {
            if (m_Content == null)
            {
                return (new Fragmented.SourceDescriptor()
                {
                    ServerUrl = m_ServerUrl,
                    Changelist = m_Changelist,
                    RootPath = m_RootPath,

                    ContentId = null
                }, (List<FragmentDescriptor>?)null);
            }

            List<FragmentDescriptor> nodes = new();
            uint rootId = m_Content.ToDescriptor2(nodes, 1024 * 128, new ConversionBufferCache());

            return (new Fragmented.SourceDescriptor()
            {
                ServerUrl = m_ServerUrl,
                Changelist = m_Changelist,
                RootPath = m_RootPath,

                ContentId = rootId
            }, nodes);
        }

        public string ServerAndPort => m_ServerUrl;

        public string? Root => m_RootPath;

        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.FileSizeInformation;

        public static Source? FromDescriptor(IObjectNameProvider nameBuilder, SourceDescriptor? descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            Source node = new(descriptor.ServerUrl, descriptor.Changelist, descriptor.RootPath);

            node.m_Content = RuntimeDirectoryNode.FromDescriptor(nameBuilder, descriptor.Content);

            return node;
        }

        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, out IP4FileInfo? node)
        {
            // TODO: Do I care about case?
            if (m_RootPath != null && depotPath.StartsWith(m_RootPath, StringComparison.OrdinalIgnoreCase) == false)
            {
                node = null;

                return false;
            }

            // I'm being asked for something from my local content, translate the remainder of the path to segments and find the sub-path.
            // TODO: Sub-elements contain full path - now. This should be optimized (if possible/meaningful)!
            string[] segments = depotPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            // string[] segments = depotPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            RuntimeFileNode subNode = m_Content.FindChildByPath(segments.Select(s => context.ObjectNameProvider.GetCanonicName(s).Canonic).ToArray(), 0);

            node = subNode;

            return true;
        }

        private bool disposedValue;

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

    class ConversionBufferCache
    {
        private Stack<ConversionBufferCacheTier> m_Tiers = new();

        public ConversionBufferCacheTier Acquire()
        {
            if (m_Tiers.Count > 0)
            {
                return m_Tiers.Pop();
            }

            return new ConversionBufferCacheTier();
        }
        public void Release(ConversionBufferCacheTier tier)
        {
            tier.Reset();
            m_Tiers.Push(tier);
        }
    }
    class ConversionBufferCacheTier
    {
        public List<Fragmented.DirectoryNodeDescriptor> FittingDirs = new();
        public List<Fragmented.FragmentNodeDescriptor> BigDirs = new();
        public List<RuntimeFileNodeDescriptor> Files = new();

        public void Reset()
        {
            FittingDirs.Clear();
            BigDirs.Clear();
            Files.Clear();
        }
    }
}
