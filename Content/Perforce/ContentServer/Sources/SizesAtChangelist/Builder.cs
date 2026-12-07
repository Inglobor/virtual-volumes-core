using System;
using System.Linq;

using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Monolithic;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist
{
    /// <summary>
    /// Constructs instance of a source.
    /// </summary>
    public class Builder
    {
        // TODO: Add _fragmented_ support here directly
        public static IContentSource? ConstructSource(IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string tickets, string? trustFile, string path, ulong changelist, CancellationToken cancellationToken)
        {
            // TODO: Continue here

            // TODO: Canonicalize
            string rootPath = path;

            // TODO Revision type!
            // TODO IIRC this only works for directories -> return type should be a directory node, not a file one
            bool result = api.GetTreeSizes(serverUrl, userName, tickets, trustFile, rootPath, (int)changelist, cancellationToken, out IDepotDirectoryNode4? node);
            IDepotDirectoryNode4? dirNode = node;

            if (dirNode == null || cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            SourceDirectoryNodeStub stub = new SourceDirectoryNodeStub(nameBuilder, dirNode);

            return new Monolithic.Source(serverUrl, changelist, rootPath, stub.ToRuntimeNode(nameBuilder) as RuntimeDirectoryNode);
        }
        public static Monolithic.Source? ConstructStreamSource(IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string tickets, string? trustFile, string path, ulong changelist, CancellationToken cancellationToken)
        {
            // TODO: Canonicalize
            string rootPath = path;

            // TODO Revision type!
            // TODO IIRC this only works for directories -> return type should be a directory node, not a file one
            bool result = api.GetStreamSizes(serverUrl, userName, tickets, trustFile, rootPath, (int)changelist, out IDepotDirectoryNode4? node, cancellationToken);

            if (node == null || cancellationToken.IsCancellationRequested)
            {
#warning TODO: ILogger usage!
                return null;
            }

            SourceDirectoryNodeStub stub = new SourceDirectoryNodeStub(nameBuilder, node);

            return new Monolithic.Source(serverUrl, changelist, string.Empty, stub.ToRuntimeNode(nameBuilder) as RuntimeDirectoryNode);
        }
    }

    /// <summary>
    /// Build-time directory node type.
    /// </summary>
    class SourceDirectoryNodeStub : SourceNodeStubBase
    {
        private List<object> m_Nodes;
        private IDepotDirectoryNode4 m_Content;

        public override string Name => m_Content.NameString;

        public SourceDirectoryNodeStub(ICanonicObjectNameBuilder builder, IDepotDirectoryNode4 dirNode)
        {
            m_Nodes = new(dirNode.Children.Count);
            m_Content = dirNode;

            foreach (var child in dirNode.Children)
            {
                if (child is IDepotDirectoryNode4 dir)
                {
                    m_Nodes.Add(new SourceDirectoryNodeStub(builder, dir));
                }
                else if (child is IFileNodeEntry4 file)
                {
                    m_Nodes.Add(ConstructRuntimeFileNode(builder, file));
                }
            }
        }

        private static RuntimeFileNode ConstructRuntimeFileNode(ICanonicObjectNameBuilder builder, IFileNodeEntry4 file)
        {
            if (file.Change == ChangeType.Delete)
            {
                throw new InvalidOperationException("Unexpected deleted file in sizes data");
            }

            if (file.Name2.HasValue == false)
            {
                throw new InvalidOperationException("Unexpected nameless file in sizes data");
            }

            DateTime fileTime = DateTimeOffset.FromUnixTimeSeconds((long)file.FileChangeTime).UtcDateTime;
            DateTime clTime = DateTimeOffset.FromUnixTimeSeconds((long)file.ChangelistTime).UtcDateTime;

            // TODO: The mechanism of passing both string and view is bad, I should have them done in struct or such
            CanonicObjectName name = builder.GetCanonicName(file.Name2.Value.Span);

            RuntimeFileNode runtimeNode = new RuntimeFileNode(name, file.TypeFlags, file.FileSize, clTime, fileTime, file.FileRevision, file.Changelist);

            return runtimeNode;
        }

        public override RuntimeNodeBase? ToRuntimeNode(IObjectNameProvider nameBuilder)
        {
            List<RuntimeNodeBase> nodes = new(m_Nodes.Count);

            foreach (var node in m_Nodes)
            {
                if (node is RuntimeFileNode file)
                {
                    nodes.Add(file);
                }
                else if (node is SourceDirectoryNodeStub dir)
                {
                    RuntimeNodeBase? subNode = dir.ToRuntimeNode(nameBuilder);

                    if (subNode != null)
                    {
                        nodes.Add(subNode);
                    }
                }
                else
                {
                    throw new InvalidOperationException("Unexpected node type");
                }
            }

            if (nodes.Any() == false)
            {
                return null;
            }

            RuntimeDirectoryNode runtimeNode = new RuntimeDirectoryNode(nameBuilder, m_Content.NameString, nodes);

            return runtimeNode;
        }
    }

    class SourceFileNodeStub : SourceNodeStubBase
    {
        public override string Name => m_Content.Name;

        private IFileNodeEntry3 m_Content;

        public SourceFileNodeStub(IFileNodeEntry3 fileNodeEntry2)
        {
            m_Content = fileNodeEntry2;
        }

        public override RuntimeNodeBase? ToRuntimeNode(IObjectNameProvider nameBuilder)
        {
            // Filter out deleted files
            // TODO: Do this earlier to conserve resources

            if (this.m_Content.Change == ChangeType.Delete)
            {
                return null;
            }

            DateTime fileTime = DateTimeOffset.FromUnixTimeSeconds((long)m_Content.FileChangeTime).UtcDateTime;
            DateTime clTime = DateTimeOffset.FromUnixTimeSeconds((long)m_Content.ChangelistTime).UtcDateTime;

            RuntimeFileNode runtimeNode = new RuntimeFileNode(nameBuilder.GetCanonicName(m_Content.Name.AsSpan()), m_Content.TypeFlags, m_Content.FileSize, clTime, fileTime, m_Content.FileRevision, m_Content.Changelist);

            return runtimeNode;
        }
    }

    abstract class SourceNodeStubBase
    {
        public abstract string Name { get; }

        public abstract RuntimeNodeBase? ToRuntimeNode(IObjectNameProvider nameBuilder);
    }
}
