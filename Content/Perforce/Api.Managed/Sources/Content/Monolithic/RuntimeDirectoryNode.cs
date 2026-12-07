using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content.Monolithic
{
    public class RuntimeDirectoryNode : RuntimeNodeBase, IP4DirectoryInfo, IP4NodeInfo
    {
        private CanonicObjectName m_Name;

        public override CanonicObjectName Name3 => m_Name;

        public override string Name => m_Name.Original.Name;
        public override ReadOnlyMemory<char> Name2 => m_Name.Original.Name.AsMemory();

        public string? ExplicitDepotPath => null;


        private Dictionary<ObjectName, RuntimeNodeBase> m_Children;

        // TODO: This should be "private/hidden"
        public Dictionary<ObjectName, RuntimeNodeBase> Children => m_Children;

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
            m_Name = objectNameBuilder.GetCanonicName(name);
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
        public RuntimeDirectoryNode(IObjectNameProvider objectNameBuilder, string? name, Dictionary<ObjectName, RuntimeNodeBase> subNodes)
        {
            m_Name = objectNameBuilder.GetCanonicName(name);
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
        // public string Name => m_Name;
        public uint? ID => null;

        public void CollectObjects(List<IP4FileSystemObjectInfo> objects, string? sourceRoot, ILogger logger)
        {
            foreach (var childNode in m_Children.Values)
            {
                switch (childNode)
                {
                    case IP4DirectoryInfo childDirectory:
                        {
                            var info = new DummyP4DirectoryInfo() { Name = childDirectory.Name, LastWriteTime = /*file.FileChangeTime*/DateTime.UtcNow, CreationTime = DateTime.UtcNow };

                            objects.Add(info);

                            break;
                        }
                    case IP4FileInfo childFile:
                        {
                            string depotPath = childFile.ParentDepotPath;

                            if (sourceRoot != null)
                            {
                                if (depotPath.StartsWith(sourceRoot))
                                {
                                    logger.LogError("File provided from source with path '{SourcePath}' has depot path prefix matching source root ({Path})", sourceRoot, depotPath);
                                }
                                else
                                {
                                    depotPath = sourceRoot.TrimEnd('/') + "/" + depotPath.TrimStart('/');
                                }
                            }

                            var info = new DummyP4FileInfo(childFile.TypeFlags, depotPath) { Name = childFile.Name, Length = childFile.Length, LastWriteTime = childFile.LastWriteTime, ChangelistTime = childFile.ChangelistTime, Revision = childFile.Revision, Changelist = childFile.Changelist };

                            objects.Add(info);

                            break;
                        }
                    default:
                        throw new InvalidOperationException("Interop error");
                }
            }
        }

        /// <summary>
        /// First changelist the information is guaranteed to be valid for.
        /// </summary>
        public ulong ValidSinceChangelist => throw new NotImplementedException();

        public RuntimeDirectoryNode FindChildByPath(ObjectName[] segments, int index)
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
            }

            if (child is not RuntimeDirectoryNode childDir)
            {
                // TODO: This should fail somehow...
                throw new NotImplementedException();
            }

            return childDir.FindChildByPath(segments, index + 1);
        }

        public DirectoryNodeDescriptor ToDescriptor()
        {
            DirectoryNodeDescriptor[] dirs = m_Children.Values.OfType<RuntimeDirectoryNode>().Select(dir => dir.ToDescriptor()).ToArray();
            FileNodeDescriptor[] files = m_Children.Values.OfType<RuntimeFileNode>().Select(file => file.ToDescriptor()).ToArray();

            return new DirectoryNodeDescriptor()
            {
                Name = m_Name.Original.Name,
                Dirs = dirs.Length > 0 ? dirs : null,
                Files = files.Length > 0 ? files : null
            };
        }

        public static RuntimeDirectoryNode? FromDescriptor(IObjectNameProvider nameBuilder, DirectoryNodeDescriptor? descriptor)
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
                foreach (var file in descriptor.Files.Select(file => RuntimeFileNode.FromDescriptor(nameBuilder, file)))
                {
                    node.m_Children[nameBuilder.GetName(file.Name)] = file;
                }
            }

            return node;
        }

        public uint ToDescriptor2(List<FragmentDescriptor> nodes, uint nodeSizeLimit)
        {
            FragmentBuildContext context = new();
            FragmentDescriptorStub stub = ToDescriptor3(context, nodes, nodeSizeLimit);

            nodes.Add(new FragmentDescriptor() { ID = (uint)nodes.Count + 1, Dir = stub.Descriptor });

            return (uint)nodes.Count;
        }

        class FragmentBuildContext
        {
            private Stack<FragmentBuildTierContext> m_Stack = new();

            public void Push(FragmentBuildTierContext context)
            {
                context.Reset();
                m_Stack.Push(context);
            }
            public FragmentBuildTierContext Pop()
            {
                if (m_Stack.Count == 0)
                {
                    return new();
                }

                return m_Stack.Pop();
            }
        }

        class FragmentBuildTierContext
        {
            public List<FileNodeDescriptor> Files { get; init; } = new();
            public List<Fragmented.DirectoryNodeDescriptor> fitting { get; init; } = new();

            public List<FragmentDescriptor> tooBig { get; init; } = new();

            internal void Reset()
            {
                // TODO: Only set pivot, don't clear!
                Files.Clear();
                tooBig.Clear();
                fitting.Clear();
            }
        }

        struct FragmentDescriptorStub
        {
            public Fragmented.DirectoryNodeDescriptor Descriptor { get; }
            public uint Size { get; }

            public FragmentDescriptorStub(Fragmented.DirectoryNodeDescriptor descriptor, uint size)
            {
                Descriptor = descriptor;
                Size = size;
            }
        }

        private FragmentDescriptorStub ToDescriptor3(FragmentBuildContext context, List<FragmentDescriptor> nodes, uint nodeSizeLimit)
        {
            return ToDescriptor3Internal(context, nodes, nodeSizeLimit);
        }

        private FragmentDescriptorStub ToDescriptor3Internal(FragmentBuildContext context, List<FragmentDescriptor> nodes, uint nodeSizeLimit)
        {
            FragmentBuildTierContext ctx = context.Pop();

            try
            {
                foreach (var child in m_Children)
                {
                    if (child.Value is RuntimeFileNode file)
                    {
                        ctx.Files.Add(file.ToDescriptor());
                    }
                    else if (child.Value is RuntimeDirectoryNode dir)
                    {
                        var ddesc = dir.ToDescriptor3(context, nodes, nodeSizeLimit);

                        if (ddesc.Size < nodeSizeLimit)
                        {
                            ctx.fitting.Add(ddesc.Descriptor);
                        }
                        else
                        {
                            var fdesc = new FragmentDescriptor() { ID = (uint)nodes.Count + 1, Dir = ddesc.Descriptor };

                            ctx.tooBig.Add(fdesc);
                            nodes.Add(fdesc);
                        }
                    }
                }

                // nodes.AddRange(ctx.tooBig);

                var descx = new Fragmented.DirectoryNodeDescriptor()
                {
                    Name = m_Name.Original.Name,
                    Dirs = ctx.fitting.Count > 0 ? ctx.fitting.ToArray() : null,
                    Files = ctx.Files.Count > 0 ? ctx.Files.ToArray() : null,
                    VDirs = ctx.tooBig.Count > 0 ? ctx.tooBig.Select(t => new FragmentNodeDescriptor() { Name = t.Dir.Name, Id = t.ID }).ToArray() : null
                };

                return new(descx, descx.ComputeSize());
            }
            finally
            {
                context.Push(ctx);
            }
        }
    }
}
