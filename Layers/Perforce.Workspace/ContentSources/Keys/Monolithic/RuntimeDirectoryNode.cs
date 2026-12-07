using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed.Sources;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Keys;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Fragmented;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Keys.Monolithic
{
    public class RuntimeDirectoryNode : RuntimeNodeBase, IP4DirectoryInfo, IP4NodeInfo
    {
        private Dictionary<ObjectName, RuntimeNodeBase> m_Children;

        /// <remarks>
        /// Subtree never has different explicit path.
        /// </remarks>
        public string? ExplicitDepotPath => null;


        /// <summary>
        /// Constructs runtime node for given directory stub.
        /// </summary>
        /// <param name="objectNameBuilder">Object name provision services.</param>
        /// <param name="name">Name of the directory.</param>
        /// <param name="subNodes">Sub-nodes of this directory (files and directories).</param>
        /// <remarks>
        /// `subNodes` is original case-keyed, so there may be duplicates when canonicalizing.
        /// </remarks>
        public RuntimeDirectoryNode(IObjectNameProvider objectNameBuilder, string? name, Dictionary<string, RuntimeNodeBase> subNodes)
        {
            m_Name = name;
            m_Children = new(subNodes.Count);

            AddChildObjects(objectNameBuilder, subNodes);

#if DEBUG_PATH_NAME_CHECKS
            System.Diagnostics.Debug.Assert(m_Children.All(c => c.Key.Name.Contains('\\') == false));
            System.Diagnostics.Debug.Assert(m_Children.All(c => c.Key.Name.Contains('/') == false));
#endif
        }

        /// <summary>
        /// Constructs runtime node for given directory stub.
        /// </summary>
        /// <param name="objectNameBuilder">Object name provision services.</param>
        /// <param name="name">Name of the directory.</param>
        /// <param name="subNodes">Sub-nodes of this directory (files and directories).</param>
        /// <remarks>
        /// `subNodes` is canonicalized, but keyed using orginal names with sub-trees merged based on canonicalization rules.
        /// </remarks>
        public RuntimeDirectoryNode(string name, Dictionary<ObjectName, RuntimeNodeBase> subNodes)
        {
            m_Name = name;
            m_Children = subNodes;

#if DEBUG_PATH_NAME_CHECKS
            System.Diagnostics.Debug.Assert(m_Children.All(c => c.Key.Name.Contains('\\') == false));
            System.Diagnostics.Debug.Assert(m_Children.All(c => c.Key.Name.Contains('/') == false));
#endif
        }

        private void AddChildObjects(IObjectNameProvider objectNameBuilder, Dictionary<string, RuntimeNodeBase> subNodes)
        {
            foreach (var subNode in subNodes)
            {
                CanonicObjectName objectName = objectNameBuilder.GetCanonicName(subNode.Key);

                if (m_Children.TryGetValue(objectName.Canonic, out RuntimeNodeBase? child))
                {
                    TryMerge(objectNameBuilder, objectName, child, subNode.Value);
                }
                else
                {
                    m_Children[objectName.Canonic] = subNode.Value;
                }
            }
        }

        private void TryMerge(IObjectNameProvider objectNameBuilder, CanonicObjectName name, RuntimeNodeBase existingChild, RuntimeNodeBase newContent)
        {
            int cmp = existingChild.Name.CompareTo(newContent.Name);

            if (existingChild is RuntimeFileNode existingFile)
            {
                if (newContent is not RuntimeFileNode newFile)
                {
                    throw new InvalidDataException();
                }

                // TODO: I could possibly use the "changelist of this file" as decisive factor, too - just use newer one
                // existingFile.

                // Merge file information ~ use preferred one
                if (cmp > 0)
                {
                    // Use "new"
                    m_Children[name.Canonic] = newContent;
                }
                // Else use "old"
            }
            else if (existingChild is RuntimeDirectoryNode existingDir)
            {
                if (newContent is not RuntimeDirectoryNode newDir)
                {
                    throw new InvalidDataException();
                }

                // Use preferred object
                if (cmp > 0)
                {
                    // Use "new"
                    m_Children[name.Canonic] = newContent;
                }
                // Else use "old"

                // Merge contents of those
                existingDir.AddChildObjects(objectNameBuilder, newDir.m_Children.ToDictionary(c => c.Key.Name, c => c.Value));
            }
            else
            {
                throw new InvalidDataException();
            }
        }

#warning TODO Continue here!!!
        // Interface
        public string Name => m_Name;
        public uint? ID => null;

        /// <summary>
        /// First changelist the information is guaranteed to be valid for.
        /// </summary>
        public ulong ValidSinceChangelist => throw new NotImplementedException();

        internal RuntimeDirectoryNode FindChildByPath(ObjectName[] segments, int index)
        {
            if (index == segments.Length)
            {
                return this;
            }

            ObjectName segment = segments[index];

            if (m_Children.TryGetValue(segment, out RuntimeNodeBase child) == false)
            {
                // TODO: This should fail somehow...
                throw new NotImplementedException();

                return null;
            }

            if (child is not RuntimeDirectoryNode childDir)
            {
                // TODO: This should fail somehow...
                throw new NotImplementedException();

                return null;
            }

            return childDir.FindChildByPath(segments, index + 1);
        }
        internal RuntimeFileNode? FindFileByName(ObjectName segment)
        {
            if (m_Children.TryGetValue(segment, out RuntimeNodeBase child) == false)
            {
                return null;
            }

            if (child is not RuntimeFileNode childFile)
            {
                return null;
            }

            return childFile;
        }

        internal DirectoryNodeDescriptor ToDescriptor()
        {
            DirectoryNodeDescriptor[] dirs = m_Children.Values.OfType<RuntimeDirectoryNode>().Select(dir => dir.ToDescriptor()).ToArray();
            RuntimeFileNodeDescriptor[] files = m_Children.Values.OfType<RuntimeFileNode>().Select(file => file.ToDescriptor()).ToArray();

            return new DirectoryNodeDescriptor()
            {
                Name = m_Name,
                Dirs = dirs.Length > 0 ? dirs : null,
                Files = files.Length > 0 ? files : null
            };
        }

        internal static RuntimeDirectoryNode? FromDescriptor(IObjectNameProvider nameBuilder, DirectoryNodeDescriptor? descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            RuntimeDirectoryNode node = new(nameBuilder, descriptor.Name, new Dictionary<string, RuntimeNodeBase>());

            if (descriptor.Dirs != null)
            {
                foreach (var dir in descriptor.Dirs.Select(dir => FromDescriptor(nameBuilder, dir)))
                {
                    node.m_Children[nameBuilder.GetName(dir.Name)] = dir;
                }
            }

            if (descriptor.Files != null)
            {
                foreach (var file in descriptor.Files.Select(file => RuntimeFileNode.FromDescriptor(file)))
                {
                    node.m_Children[nameBuilder.GetName(file.Name)] = file;
                }
            }

            return node;
        }

        internal uint ToDescriptor2(List<FragmentDescriptor> nodes, uint nodeSizeLimit, ConversionBufferCache context)
        {
            (Fragmented.DirectoryNodeDescriptor desc, uint size) = ToDescriptor3(nodes, nodeSizeLimit, context);

            nodes.Add(new FragmentDescriptor() { ID = (uint)nodes.Count + 1, Dir = desc });

            return (uint)nodes.Count;
        }

        internal (Fragmented.DirectoryNodeDescriptor, uint) ToDescriptor3(List<FragmentDescriptor> nodes, uint nodeSizeLimit, ConversionBufferCache context)
        {
            ConversionBufferCacheTier localContext = context.Acquire();

            foreach (var child in m_Children)
            {
                if (child.Value is RuntimeDirectoryNode dir)
                {
                    var desc = dir.ToDescriptor3(nodes, nodeSizeLimit, context);

                    if (desc.Item2 < nodeSizeLimit)
                    {
                        localContext.FittingDirs.Add(desc.Item1);
                    }
                    else
                    {
                        var desc2 = new FragmentDescriptor() { ID = (uint)nodes.Count + 1, Dir = desc.Item1 };

                        localContext.BigDirs.Add(new FragmentNodeDescriptor() { Name = desc2.Dir.Name, Id = desc2.ID });
                        nodes.Add(desc2);
                    }
                }
                else if (child.Value is RuntimeFileNode file)
                {
                    localContext.Files.Add(file.ToDescriptor());
                }
            }

            var descx = new Fragmented.DirectoryNodeDescriptor()
            {
                Name = m_Name,
                Dirs = localContext.FittingDirs.Count > 0 ? localContext.FittingDirs.ToArray() : null,
                Files = localContext.Files.Count > 0 ? localContext.Files.ToArray() : null,
                VDirs = localContext.BigDirs.Count > 0 ? localContext.BigDirs.ToArray() : null
            };

            context.Release(localContext);

            return (descx, descx.ComputeSize());
        }

        public void AddRuntimeNode(ObjectName objectName, RuntimeNodeBase node)
        {
            m_Children[objectName] = node;
        }
    }
}
