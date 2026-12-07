using Microsoft.Extensions.Logging;

using System.Diagnostics.CodeAnalysis;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Fragmented;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic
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
        private bool disposedValue;

        internal void SetServer(string serverAndPort)
        {
            m_ServerUrl = serverAndPort;
        }

        private Source(string serverUrl, ulong changelist, string rootPath)
        {
            m_ServerUrl = serverUrl;
            m_Changelist = changelist;
            m_RootPath = rootPath;
        }

        public Source(string serverUrl, ulong changelist, string rootPath, RuntimeDirectoryNode content)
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
                Content = m_Content?.ToDescriptor()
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
                }, null);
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
        public ContentSourceCapabilities Capabilities => ContentSourceCapabilities.ContentKeys;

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
        public bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, [NotNullWhen(true)] out IP4FileInfo? node)
        {
            // throw new NotImplementedException();

            // TODO: Do I care about case?
            if (depotPath.StartsWith(m_RootPath, StringComparison.OrdinalIgnoreCase) == false)
            {
                node = null;

                return false;
            }

// #error TODO: keys in m_Content lookup shall not be down-cased but rather canonical!

            // Looks like I'm being asked for something from my local content, translate the remainder of the path to segments and find the sub-path.
            string[] segments = depotPath.Substring(m_RootPath.Length).Split('/', StringSplitOptions.RemoveEmptyEntries);
            RuntimeDirectoryNode subNode = m_Content.FindChildByPath(segments.Select(s => context.ObjectNameProvider.GetName(s)).Take(segments.Length - 1).ToArray(), 0);

            node = subNode.FindFileByName(context.ObjectNameProvider.GetName(segments.Last()));

            return node != null;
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
        public List<FragmentNodeDescriptor> BigDirs = new();
        public List<RuntimeFileNodeDescriptor> Files = new();

        public void Reset()
        {
            FittingDirs.Clear();
            BigDirs.Clear();
            Files.Clear();
        }
    }
}
