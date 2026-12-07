using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed.Sources;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Monolithic;
using WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.Fragmented;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes.Monolithic
{
    public class RuntimeDirectoryNode : RuntimeNodeBase, IP4DirectoryInfo, IP4NodeInfo
    {
        private CanonicObjectName m_Name;

        // public override ReadOnlyMemory<char> Name2 => base.Name2;
        public override string Name => m_Name.Original.Name;
        public override CanonicObjectName Name3 => m_Name;


        private Dictionary<ObjectName, RuntimeNodeBase> m_Children;

        /// <remarks>
        /// Subtree never has different explicit path.
        /// </remarks>
        public string? ExplicitDepotPath => null;

        public RuntimeDirectoryNode(IObjectNameProvider objectNameBuilder, string? name, List<RuntimeNodeBase> subNodes)
        {
            m_Name = objectNameBuilder.GetCanonicName(name);

            m_Children = new(subNodes.Count);

            AddChildObjects(objectNameBuilder, subNodes);

#if DEBUG_PATH_NAME_CHECKS
            System.Diagnostics.Debug.Assert(m_Children.All(c => c.Key.Name.Contains('\\') == false));
            System.Diagnostics.Debug.Assert(m_Children.All(c => c.Key.Name.Contains('/') == false));
#endif
        }

        private void AddChildObjects(IObjectNameProvider objectNameBuilder, List<RuntimeNodeBase> subNodes)
        {
            foreach (var subNode in subNodes)
            {
                CanonicObjectName objectName = subNode.Name3;

                if (m_Children.TryGetValue(objectName.Canonic, out RuntimeNodeBase? child))
                {
                    TryMerge(objectNameBuilder, objectName, child, subNode);
                }
                else
                {
                    m_Children[objectName.Canonic] = subNode;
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
                existingDir.AddChildObjects(objectNameBuilder, newDir.m_Children.Values.ToList());
            }
            else
            {
                throw new InvalidDataException();
            }
        }

#warning TODO Continue here!!!
        // Interface
        public uint? ID => null;

        /// <summary>
        /// First changelist the information is guaranteed to be valid for.
        /// </summary>
        public ulong ValidSinceChangelist => throw new NotImplementedException();

        internal RuntimeFileNode FindChildByPath(ObjectName[] segments, int index)
        {
            if (index == segments.Length)
            {
                throw new NotImplementedException();
                // return this;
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
                if (index + 1 == segments.Length && child is RuntimeFileNode childFile)
                {
                    return childFile;
                }

                // TODO: This should fail somehow...
                throw new NotImplementedException();

                return null;
            }

            return childDir.FindChildByPath(segments, index + 1);
        }

        internal DirectoryNodeDescriptor ToDescriptor(DescriptorContext context)
        {
            DescriptorCallContext tierContext = context.GetCallContext();

            foreach (var child in m_Children.Values)
            {
                if (child is RuntimeDirectoryNode dir)
                {
                    tierContext.Dirs.Add(dir.ToDescriptor(context));
                }
                else if (child is RuntimeFileNode file)
                {
                    tierContext.Files.Add(file.ToDescriptor());
                }
                else
                {
                    throw new InvalidOperationException("Unexpected child type");
                }
            }

            var descriptor = new DirectoryNodeDescriptor()
            {
                Name = m_Name.Original.Name,
                Dirs = tierContext.Dirs.Count > 0 ? tierContext.Dirs.ToArray() : null,
                Files = tierContext.Files.Count > 0 ? tierContext.Files.ToArray() : null
            };

            context.ReleaseCallContext(tierContext);

            return descriptor;
        }

        internal static RuntimeDirectoryNode? FromDescriptor(IObjectNameProvider nameBuilder, DirectoryNodeDescriptor? descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            RuntimeDirectoryNode node = new(nameBuilder, descriptor.Name, new());

#warning TODO: Use ON from instances themselves, don't query it again!!
            if (descriptor.Dirs != null)
            {
                foreach (var dir in descriptor.Dirs.Select(dir => FromDescriptor(nameBuilder, dir)))
                {
                    node.m_Children[nameBuilder.GetName(dir.Name)] = dir;
                }
            }

            if (descriptor.Files != null)
            {
                foreach (var file in descriptor.Files.Select(file => RuntimeFileNode.FromDescriptor(nameBuilder, file)))
                {
                    node.m_Children[nameBuilder.GetName(file.Name)] = file;
                }
            }

            return node;
        }

        internal uint ToDescriptor2(List<FragmentDescriptor> nodes, uint nodeSizeLimit)
        {
            (Fragmented.DirectoryNodeDescriptor desc, uint size) = ToDescriptor3(nodes, nodeSizeLimit, new());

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
                        var desc2 = new Fragmented.FragmentDescriptor() { ID = (uint)nodes.Count + 1, Dir = desc.Item1 };

                        localContext.BigDirs.Add(new Fragmented.FragmentNodeDescriptor() { Name = desc2.Dir.Name, Id = desc2.ID });
                        nodes.Add(desc2);
                    }
                }
                else if (child.Value is RuntimeFileNode file)
                {
                    localContext.Files.Add(file.ToDescriptor());
                }
                else
                {
                    throw new InvalidOperationException("Unexpected type");
                }
            }

            var descx = new Fragmented.DirectoryNodeDescriptor()
            {
                Name = m_Name.Original.Name,
                Dirs = localContext.FittingDirs.Count > 0 ? localContext.FittingDirs.ToArray() : null,
                Files = localContext.Files.Count > 0 ? localContext.Files.ToArray() : null,
                VDirs = localContext.BigDirs.Count > 0 ? localContext.BigDirs.ToArray() : null
            };

            context.Release(localContext);

            return (descx, descx.ComputeSize());
        }
    }

    public class DescriptorCallContext
    {
        public List<DirectoryNodeDescriptor> Dirs { get; } = new();
        public List<RuntimeFileNodeDescriptor> Files { get; } = new();

        internal void Clear()
        {
            Dirs.Clear();
            Files.Clear();
        }
    }

    public class DescriptorContext
    {
        private readonly Stack<DescriptorCallContext> m_Cache = new();

        public DescriptorCallContext GetCallContext()
        {
            if (m_Cache.Count == 0)
            {
                return new DescriptorCallContext();
            }
            else
            {
                return m_Cache.Pop();
            }
        }
        public void ReleaseCallContext(DescriptorCallContext instance)
        {
            instance.Clear();

            m_Cache.Push(instance);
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
