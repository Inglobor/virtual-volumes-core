using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented
{
    /// <summary>
    /// Internal directory within a content fragment.
    /// </summary>
    public class RuntimeDirectoryNode : RuntimeNodeBase, IP4DirectoryInfo, IP4NodeInfo
    {
        private CanonicObjectName m_Name;

        public override CanonicObjectName Name3 => m_Name;

        public override string Name => m_Name.Original.Name;
        public override ReadOnlyMemory<char> Name2 => m_Name.Original.Name.AsMemory();

        public string? ExplicitDepotPath => null;


        // TODO: I'm not quite sure whether I want to use ON or CON here, likely just ON as I don't need the original name here?
        private Dictionary<ObjectName, uint> m_Children2;

        private const uint TypePrefixMask = 0xf0000000;
        private const uint FileEntryPrefix = 0x00000000;
        private const uint DirEntryPrefix = 0x80000000;
        private const uint VDirEntryPrefix = 0xc0000000;

        private FileNodeDescriptor[]? m_Files;
        private RuntimeDirectoryNode[]? m_Dirs;
        private FragmentNodeDescriptor[]? m_VDirs;

        public RuntimeDirectoryNode(CanonicObjectName? name)
        {
            m_Name = name;
        }

        // Interface
        // public string Name => m_Name;
        public uint? ID => null;

        public void CollectObjects(List<IP4FileSystemObjectInfo> objects, string? sourceRoot, ILogger logger)
        {
            foreach (var childNodeIdx in m_Children2.Values)
            {
                uint kind = childNodeIdx & TypePrefixMask;
                int index = (int)(childNodeIdx & ~TypePrefixMask);

                switch (kind)
                {
                    case FileEntryPrefix:
                        {
                            var childFile = m_Files[index];
                            string parentDepotPath = childFile.ParentDepotPath;
                            
                            var info = new DummyP4FileInfo(childFile.TypeFlags, parentDepotPath) { Name = childFile.Name, Length = Platform_GetFileLength(childFile), LastWriteTime = new DateTime(childFile.LastWriteTimeInSeconds * TimeSpan.TicksPerSecond), ChangelistTime = new DateTime(childFile.ChangelistTimeInSeconds * TimeSpan.TicksPerSecond), Revision = childFile.FileRevision, Changelist = childFile.Changelist };

                            objects.Add(info);

                            break;
                        }
                    case DirEntryPrefix:
                        {
                            var childDirectory = m_Dirs[index];
                            var info = new DummyP4DirectoryInfo() { Name = childDirectory.Name, LastWriteTime = /*file.FileChangeTime*/DateTime.UtcNow, CreationTime = DateTime.UtcNow };

                            objects.Add(info);

                            break;
                        }
                    case VDirEntryPrefix:
                        {
                            var childDirectory = m_VDirs[index];
                            var info = new DummyP4DirectoryInfo() { Name = childDirectory.Name, LastWriteTime = /*file.FileChangeTime*/DateTime.UtcNow, CreationTime = DateTime.UtcNow };

                            objects.Add(info);

                            break;
                        }
                    default:
                        throw new InvalidOperationException("Interop error");
                }
            }
        }

        private static ulong? Platform_GetFileLength(FileNodeDescriptor childFile)
        {
            // TODO: It's not this simple perhaps, cases such as UTF file type _may_ add BOM on top of regular size.
            return childFile.IsTextual ? null : childFile.Length;
        }

        /// <summary>
        /// First changelist the information is guaranteed to be valid for.
        /// </summary>
        public ulong ValidSinceChangelist => throw new NotImplementedException();

        public RuntimeDirectoryNode FindChildByPath(ITmpCsRequestContext context, ObjectName[] segments, int index, IFragmentedContentSource source, ILogger logger)
        {
            if (index == segments.Length)
            {
                return this;
            }

            ObjectName segment = segments[index];

            if (m_Children2.TryGetValue(segment, out uint childIdx) == false)
            {
                logger.LogError("Failed to find child object '{Name}' in local lookup (available: {Names}). Full path to this point was '{Path}'", segment, string.Join(", ", m_Children2.Keys.Select(k => $"'{k}'")), string.Join(string.Empty, segments.Take(index + 1).Select(k => $"/{k}")));

                // TODO: This should fail somehow...
                throw new NotImplementedException();

                return null;
            }

            if ((childIdx & TypePrefixMask) == VDirEntryPrefix)
            {
                var dir = m_VDirs[(int)(childIdx & ~TypePrefixMask)];
                RuntimeDirectoryNode root = source.GetFragment(context, dir.Id);

                return root.FindChildByPath(context, segments, index + 1, source, logger);
            }

            if ((childIdx & TypePrefixMask) == DirEntryPrefix)
            {
                RuntimeDirectoryNode childDir = m_Dirs[(int)(childIdx & ~TypePrefixMask)];

                return childDir.FindChildByPath(context, segments, index + 1, source, logger);
            }

            // TODO: This should fail somehow...
            throw new NotImplementedException();

            return null;
        }

        public static RuntimeDirectoryNode FromDescriptor(IObjectNameProvider nameBuilder, DirectoryNodeDescriptor descriptor)
        {
            RuntimeDirectoryNode node = new(nameBuilder.GetCanonicName(descriptor.Name));

            node.m_Children2 = new Dictionary<ObjectName, uint>((descriptor.Dirs?.Length ?? 0) + (descriptor.VDirs?.Length ?? 0) + (descriptor.Files?.Length ?? 0));

            if (descriptor.Dirs != null)
            {
                node.m_Dirs = new RuntimeDirectoryNode[descriptor.Dirs.Length];

                for (int index = 0; index < descriptor.Dirs.Length; ++index)
                {
                    var name = nameBuilder.GetCanonicName(descriptor.Dirs[index].Name);
                    // TODO: Do I want to use the ON/CON within the child?
                    var dirX = FromDescriptor(nameBuilder, descriptor.Dirs[index]);

                    // Here I'm just replacing as the data is not expected to be invalid at this point (so no duplicates etc.)
                    node.m_Children2[name.Canonic] = (uint)index | DirEntryPrefix;
                    node.m_Dirs[index] = dirX;
                }
            }

            if (descriptor.Files != null)
            {
                node.m_Files = descriptor.Files;

                for (int index = 0; index < descriptor.Files.Length; ++index)
                {
                    var name = nameBuilder.GetCanonicName(descriptor.Files[index].Name);

                    node.m_Children2[name.Canonic] = (uint)index | FileEntryPrefix;
                }
            }

            if (descriptor.VDirs != null)
            {
                node.m_VDirs = descriptor.VDirs;

                for (int index = 0; index < descriptor.VDirs.Length; ++index)
                {
                    var name = nameBuilder.GetCanonicName(descriptor.VDirs[index].Name);

                    node.m_Children2[name.Canonic] = (uint)index | VDirEntryPrefix;
                }
            }

            return node;
        }
    }
}
