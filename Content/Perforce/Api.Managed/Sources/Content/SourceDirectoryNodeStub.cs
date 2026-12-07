using System.Diagnostics;

using WW.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content.Monolithic;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content
{
    /// <summary>
    /// Build-time directory node type.
    /// </summary>
    public class SourceDirectoryNodeStub
    {
        internal static RuntimeFileNode ConstructRuntimeFileNode(ICanonicObjectNameBuilder builder, CanonicObjectName name, IFileNodeEntry4 file)
        {
            if (file.Change == ChangeType.Delete)
            {
                throw new InvalidOperationException("Unexpected deleted file in source data");
            }

            if (file.Name2.HasValue == false)
            {
                throw new InvalidOperationException("Unexpected nameless file in source data");
            }

            DateTime fileTime = DateTimeOffset.FromUnixTimeSeconds((long)file.FileChangeTime).UtcDateTime;
            DateTime clTime = DateTimeOffset.FromUnixTimeSeconds((long)file.ChangelistTime).UtcDateTime;

            string depotPrefix = file.DepotPath.LastIndexOf('/') == -1 ? string.Empty : file.DepotPath.Substring(0, file.DepotPath.LastIndexOf('/'));

            RuntimeFileNode runtimeNode = new RuntimeFileNode(name, file.TypeFlags, file.FileSize, clTime, fileTime, file.FileRevision, file.Changelist, depotPrefix);

            return runtimeNode;
        }
        
        /// <summary>
        /// Entry point for "version #3" construction.
        /// </summary>
        public static RuntimeDirectoryNode TryConstruct3_Root(IObjectNameProvider nameBuilder, IDepotDirectoryNode4 node)
        {
            return TryConstruct3_Node(new ConstructionContext(), nameBuilder, node);
        }

        private static RuntimeDirectoryNode TryConstruct3_Node(ConstructionContext constructionContext, IObjectNameProvider nameBuilder, IDepotDirectoryNode4 node)
        {
            return TryConstruct3_Node2(constructionContext, nameBuilder, node, node.Children);
        }

        internal static RuntimeDirectoryNode TryConstruct3_Node2(ConstructionContext constructionContext, IObjectNameProvider nameBuilder, IDepotDirectoryNode4 node, IList<INodeEntryBase4> children)
        {
            ConstructionTierContext tierContext = constructionContext.GetContext();

            try
            {
                // Group all children by name
                foreach (var child in children)
                {
                    CanonicObjectName name = nameBuilder.GetCanonicName(child.Name.Value.Span);

                    if (tierContext.SNLookup.TryGetValue(name.Canonic, out SingleNameContext? nameContext) == false)
                    {
                        tierContext.SNLookup[name.Canonic] = nameContext = constructionContext.GetSNContext();
                    }

                    nameContext.Add(name, child);
                }

                // Process every group individually
                foreach (var child in tierContext.SNLookup)
                {
                    RuntimeNodeBase runtimeChild = child.Value.GetRuntimeNode(constructionContext, tierContext, nameBuilder);

                    tierContext.RuntimeChildren.Add(runtimeChild);
                    constructionContext.ReleaseContext(child.Value);
                }

                return new RuntimeDirectoryNode(nameBuilder, node.NameString, tierContext.RuntimeChildren.ToDictionary(rc => rc.Name3.Original));
            }
            finally
            {
                constructionContext.ReleaseContext(tierContext);
            }
        }
    }

    class ConstructionContext
    {
        private Stack<ConstructionTierContext> m_Contexts = new();
        private Stack<SingleNameContext> m_SNContexts = new();

        public Dictionary<IDepotDirectoryNode4, ulong> LatestChangeLists = new();

        public SingleNameContext GetSNContext()
        {
            if (m_SNContexts.Count == 0)
            {
                return new();
            }
            else
            {
                return m_SNContexts.Pop();
            }
        }

        public void ReleaseContext(SingleNameContext context)
        {
            context.Reset();

            m_SNContexts.Push(context);
        }

        public ConstructionTierContext GetContext()
        {
            if (m_Contexts.Count == 0)
            {
                return new();
            }
            else
            {
                return m_Contexts.Pop();
            }
        }

        public void ReleaseContext(ConstructionTierContext context)
        {
            context.Reset();

            m_Contexts.Push(context);
        }

        internal ulong GetDepotDirLatestChangelist(IDepotDirectoryNode4 dir)
        {
            return dir.ComputeLatestChangelistWithCache(LatestChangeLists);
        }
    }

    class ConstructionTierContext
    {
        public Dictionary<ObjectName, SingleNameContext> SNLookup = new();
        public List<RuntimeNodeBase> RuntimeChildren = new();

        public List<INodeEntryBase4> NodesToMerge { get; init; } = new();

        public void Reset()
        {
            SNLookup.Clear();
            RuntimeChildren.Clear();
            NodesToMerge.Clear();
        }

        internal List<INodeEntryBase4> GetNodesToMerge()
        {
            return NodesToMerge;
        }

        internal void ReleaseNodesToMerge()
        {
            NodesToMerge.Clear();
        }
    }

    struct SingleNameChildData
    {
        public CanonicObjectName Name { get; init; }
        public INodeEntryBase4 Node { get; init; }
    }

    class SingleNameContext
    {
        private List<SingleNameChildData> m_Children = new();

        public void Reset()
        {
            m_Children.Clear();
        }

        internal void Add(CanonicObjectName name, INodeEntryBase4 child)
        {
            m_Children.Add(new() { Name = name, Node = child });
        }

        internal RuntimeNodeBase GetRuntimeNode(ConstructionContext constructionContext, ConstructionTierContext tierContext, IObjectNameProvider nameBuilder)
        {
            SingleNameChildData? mostRecentNode = m_Children[0];

            if (m_Children.Count > 1)
            {
                ulong mostRecentNodeCl = 0;

                foreach (var child in m_Children)
                {
                    if (child.Node is IFileNodeEntry4 file)
                    {
                        if ((mostRecentNode == null) || (file.Changelist > mostRecentNodeCl))
                        {
                            mostRecentNode = child;
                            mostRecentNodeCl = file.Changelist;
                        }
                    }
                    else if (child.Node is IDepotDirectoryNode4 dir)
                    {
                        ulong nodeCl = constructionContext.GetDepotDirLatestChangelist(dir);

                        if ((mostRecentNode == null) || (nodeCl > mostRecentNodeCl))
                        {
                            mostRecentNode = child;
                            mostRecentNodeCl = nodeCl;
                        }
                    }
                    else
                    {
                        Debug.Assert(false);
                    }
                }
            }

            if (mostRecentNode!.Value.Node is IFileNodeEntry4 fileEntry)
            {
                return SourceDirectoryNodeStub.ConstructRuntimeFileNode(nameBuilder, mostRecentNode.Value.Name, fileEntry);
            }

            if (mostRecentNode!.Value.Node is IDepotDirectoryNode4 dirEntry)
            {
                List<INodeEntryBase4> nodesToMerge = tierContext.GetNodesToMerge();

                try
                {
                    foreach (var child in m_Children)
                    {
                        if (child.Node is IDepotDirectoryNode4 dir)
                        {
                            tierContext.NodesToMerge.AddRange(dir.Children);
                        }
                    }

                    return SourceDirectoryNodeStub.TryConstruct3_Node2(constructionContext, nameBuilder, dirEntry, nodesToMerge);
                }
                finally
                {
                    tierContext.ReleaseNodesToMerge();
                }
            }
            else
            {
                throw new AssertFalseException("Unexpected child object type");
            }
        }
    }

    static class IDepotDirectoryNode4Extensions
    {
        public static ulong ComputeLatestChangelistWithCache(this IDepotDirectoryNode4 node, Dictionary<IDepotDirectoryNode4, ulong> latestChangeLists)
        {
            if (latestChangeLists.TryGetValue(node, out ulong latestChangelist))
            {
                return latestChangelist;
            }

            ulong latest = 0;

            foreach (var child in node.Children)
            {
                if (child is IDepotDirectoryNode4 dir)
                {
                    latest = Math.Max(latest, dir.ComputeLatestChangelistWithCache(latestChangeLists));
                }
                else if (child is IFileNodeEntry4 file)
                {
                    latest = Math.Max(latest, file.Changelist);
                }
                else
                {
                    Debug.Assert(false, "Unexpected type");
                }
            }

            latestChangeLists[node] = latest;

            return latest;
        }
    }
}
