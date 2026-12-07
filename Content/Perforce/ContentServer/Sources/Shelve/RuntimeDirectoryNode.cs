using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Shelve
{
    class RuntimeDirectoryNode : RuntimeNodeBase, IP4DirectoryInfo, IP4NodeInfo
    {
        private Dictionary<ObjectName, RuntimeNodeBase> m_Children;

        /// <remarks>
        /// Subtree never has different explicit path.
        /// </remarks>
        public string? ExplicitDepotPath => null;


        public RuntimeDirectoryNode(IObjectNameProvider objectNameBuilder, string? name, Dictionary<string, RuntimeNodeBase> subNodes)
        {
            m_Name = name;
            m_Children = new(subNodes.Count);

            AddChildObjects(objectNameBuilder, subNodes);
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

        public void CollectObjects(List<IP4FileSystemObjectInfo> objects, string? sourceRoot, ILogger logger)
        {
            foreach (var childNode in m_Children.Values)
            {
                switch (childNode)
                {
                    case IP4DirectoryInfo childDirectory:
                        {
                            var info = new Api.Managed.Sources.DummyP4DirectoryInfo() { Name = childDirectory.Name, LastWriteTime = /*file.FileChangeTime*/DateTime.UtcNow, CreationTime = DateTime.UtcNow };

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

                            var info = new Api.Managed.Sources.DummyP4FileInfo(childFile.TypeFlags, depotPath) { Name = childFile.Name, Length = childFile.Length, LastWriteTime = childFile.LastWriteTime, ChangelistTime = childFile.ChangelistTime, Revision = childFile.Revision, IsDeleted = childFile.IsDeleted, Changelist = childFile.Changelist };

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
        public ulong ValidSinceChangelist  => throw new NotImplementedException();

        internal RuntimeDirectoryNode? FindChildByPath(ObjectName[] segments, int index)
        {
            if (index == segments.Length)
            {
                return this;
            }

            ObjectName segment = segments[index];

            if (m_Children.TryGetValue(segment, out RuntimeNodeBase child) == false)
            {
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

        internal DirectoryNodeDescriptor ToDescriptor()
        {
            DirectoryNodeDescriptor[] dirs = m_Children.Values.OfType<RuntimeDirectoryNode>().Select(dir => dir.ToDescriptor()).ToArray();
            FileNodeDescriptor[] files = m_Children.Values.OfType<RuntimeFileNode>().Select(file => file.ToDescriptor()).ToArray();

            return new DirectoryNodeDescriptor()
            {
                Name = m_Name,
                Dirs = (dirs.Length > 0 ? dirs : null),
                Files = (files.Length > 0 ? files : null)
            };
        }
        
        internal static RuntimeDirectoryNode? FromDescriptor(IObjectNameProvider objectNameBuilder, DirectoryNodeDescriptor? descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            RuntimeDirectoryNode node = new(objectNameBuilder, descriptor.Name, new());

            if (descriptor.Dirs != null)
            {
                foreach (var dir in descriptor.Dirs.Select(dir => RuntimeDirectoryNode.FromDescriptor(objectNameBuilder, dir)))
                {
                    node.m_Children[objectNameBuilder.GetName(dir.Name)] = dir;
                }
            }

            if (descriptor.Files != null)
            {
                foreach (var file in descriptor.Files.Select(file => RuntimeFileNode.FromDescriptor(file)))
                {
                    node.m_Children[objectNameBuilder.GetName(file.Name)] = file;
                }
            }

            return node;
        }
    }
}
