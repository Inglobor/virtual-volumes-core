using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed.Sources;
using WW.VV.Content.Perforce.ContentServer.Debug;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Fragmented
{
    class RuntimeDirectoryNode : RuntimeNodeBase, IP4DirectoryInfo, IP4NodeInfo
    {
        private string m_Name;

        public override string Name => m_Name;

        private Dictionary<ObjectName, uint> m_Children2;
        private const uint TypePrefixMask = 0xf0000000;
        private const uint FileEntryPrefix = 0x00000000;
        private const uint DirEntryPrefix = 0x80000000;
        private const uint VDirEntryPrefix = 0xc0000000;

        private RuntimeFileNodeDescriptor[]? m_Files;
        private RuntimeDirectoryNode[]? m_Dirs;
        private FragmentNodeDescriptor[]? m_VDirs;

        public string? ExplicitDepotPath => null;


        public RuntimeDirectoryNode(string? name)
        {
            m_Name = name;
        }

#warning TODO Continue here!!!
        // Interface
        public uint? ID => null;
        private static ulong? Platform_GetFileLength(RuntimeFileNodeDescriptor childFile)
        {
            // I'm in _sizes_, everything has valid size.
            return childFile.Length;
        }

        /// <summary>
        /// First changelist the information is guaranteed to be valid for.
        /// </summary>
        public ulong ValidSinceChangelist => throw new NotImplementedException();

        internal DummyP4FileInfo? FindChildByPath(ITmpCsRequestContext context, ObjectName[] segments, int index, Source fragmentedSource, ILogger logger)
        {
            if (index == segments.Length)
            {
                throw new NotImplementedException();

                // return this;
            }

            ObjectName segment = segments[index];

            if (m_Children2.TryGetValue(segment, out uint childIdx) == false)
            {
                logger.LogError("FindChildByPath: Unexpected: could not find child object '{Segment}' in node children ({Names})", segment.ToString(), string.Join(", ", m_Children2.Keys));

                return null;
            }

            if ((childIdx & TypePrefixMask) == VDirEntryPrefix)
            {
                var dir = m_VDirs[(int)(childIdx & ~TypePrefixMask)];
                RuntimeDirectoryNode root = fragmentedSource.GetFragment(context, dir.Id);

                return root.FindChildByPath(context, segments, index + 1, fragmentedSource, logger);
            }

            if ((childIdx & TypePrefixMask) == DirEntryPrefix)
            {
                RuntimeDirectoryNode childDir = m_Dirs[(int)(childIdx & ~TypePrefixMask)];

                return childDir.FindChildByPath(context, segments, index + 1, fragmentedSource, logger);
            }

            if ((childIdx & TypePrefixMask) == FileEntryPrefix)
            {
                var childFile = m_Files[(int)(childIdx & ~TypePrefixMask)];

                return new DummyP4FileInfo(childFile.TypeFlags, string.Empty) { Name = childFile.Name, Length = Platform_GetFileLength(childFile), ChangelistTime = new DateTime(childFile.ChangelistTimeTicks), Revision = childFile.FileRevision, Changelist = childFile.Changelist };
            }

            // TODO: This should fail somehow...
            throw new NotImplementedException();

            return null;
        }

        internal static RuntimeDirectoryNode FromDescriptor(IObjectNameProvider nameBuilder, DirectoryNodeDescriptor descriptor)
        {
            RuntimeDirectoryNode node = new(descriptor.Name);

            node.m_Children2 = new Dictionary<ObjectName, uint>((descriptor.Dirs?.Length ?? 0) + (descriptor.VDirs?.Length ?? 0) + (descriptor.Files?.Length ?? 0));

            if (descriptor.Dirs != null)
            {
                node.m_Dirs = new RuntimeDirectoryNode[descriptor.Dirs.Length];

                for (int index = 0; index < descriptor.Dirs.Length; ++index)
                {
                    var name = nameBuilder.GetCanonicName(descriptor.Dirs[index].Name);
                    var dirX = FromDescriptor(nameBuilder, descriptor.Dirs[index]);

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
