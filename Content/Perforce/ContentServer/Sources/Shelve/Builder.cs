using System;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Shelve
{
    /// <summary>
    /// Constructs instance of a source.
    /// </summary>
    public class Builder
    {
        public static IContentSource? ConstructSource(IContentApi api, IObjectNameProvider nameBuilder, string serverUrl, string userName, string tickets, string? trustFile, string path, ulong changelist)
        {
            // TODO: Continue here

            // TODO: Canonicalize
            string rootPath = path;

            // TODO Revision type!
            // TODO IIRC this only works for directories -> return type should be a directory node, not a file one
            bool result = api.GetShelveContent(serverUrl, userName, tickets, trustFile, (int)changelist, rootPath, out IDirNodeEntry3? node);
            DirNodeEntry2 dirNode = (node as DirNodeEntry2)!;

            if (dirNode == null)
            {
                return null;
            }

            SourceDirectoryNodeStub stub = new SourceDirectoryNodeStub(dirNode);

            return new Source(serverUrl, changelist, string.Empty, stub.ToRuntimeNode(nameBuilder) as RuntimeDirectoryNode);
        }
    }

    /// <summary>
    /// Build-time directory node type.
    /// </summary>
    class SourceDirectoryNodeStub : SourceNodeStubBase
    {
        private List<SourceNodeStubBase> m_Nodes = new();
        private DirNodeEntry2 m_Content;

        public override string Name => m_Content.Name;

        public SourceDirectoryNodeStub(DirNodeEntry2 dirNode)
        {
            m_Content = dirNode;
            // TODO: Pattern match?
            m_Nodes = dirNode.Children.Values.Select(child => (SourceNodeStubBase)(child is DirNodeEntry2 ? new SourceDirectoryNodeStub(child as DirNodeEntry2) : new SourceFileNodeStub(child as FileNodeEntry2))).ToList();
        }
                
        public override RuntimeNodeBase? ToRuntimeNode(IObjectNameProvider nameBuilder)
        {
            Dictionary<string, RuntimeNodeBase> nodes = new(m_Nodes.Count);

            foreach (var node in m_Nodes)
            {
                RuntimeNodeBase? subNode = node.ToRuntimeNode(nameBuilder);

                if (subNode != null)
                {
                    nodes[node.Name] = subNode;
                }
            }

            if (nodes.Any() == false)
            {
                return null;
            }

            RuntimeDirectoryNode runtimeNode = new RuntimeDirectoryNode(nameBuilder, m_Content.Name, nodes);

            return runtimeNode;
        }
    }

    class SourceFileNodeStub : SourceNodeStubBase
    {
        public override string Name => m_Content.Name;

        private FileNodeEntry2 m_Content;

        public SourceFileNodeStub(FileNodeEntry2 fileNodeEntry2)
        {
            m_Content = fileNodeEntry2;
        }

        public override RuntimeNodeBase? ToRuntimeNode(IObjectNameProvider nameBuilder)
        {
            DateTime clTime = DateTimeOffset.FromUnixTimeSeconds((long)m_Content.ChangelistTime).UtcDateTime;

            RuntimeFileNode runtimeNode = new RuntimeFileNode(m_Content.Name, m_Content.TypeFlags, m_Content.FileSize, clTime, m_Content.FileRevision, m_Content.Changelist, m_Content.Digest, m_Content.DepotPath.Contains('/') ? m_Content.DepotPath.Substring(0, m_Content.DepotPath.LastIndexOf('/')) : string.Empty, isDeleted: this.m_Content.Change == ChangeType.Delete);

            return runtimeNode;
        }
    }

    abstract class SourceNodeStubBase
    {
        public abstract string Name { get; }

        public abstract RuntimeNodeBase? ToRuntimeNode(IObjectNameProvider nameBuilder);
    }
}
