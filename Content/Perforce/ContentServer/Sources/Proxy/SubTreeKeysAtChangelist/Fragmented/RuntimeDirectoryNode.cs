using Microsoft.Extensions.Logging;

using System;

using WW.VV.Common.Paths;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist.Fragmented
{
    /// <summary>
    /// Internal directory within a content fragment.
    /// </summary>
    class RuntimeDirectoryNode : RuntimeNodeBase, IP4DirectoryInfo, IP4NodeInfo
    {
        // TODO: I'm not quite sure whether I want to use ON or CON here, likely just ON as I don't need the original name here?
        private Dictionary<ObjectName, uint> m_Children2;

        private const uint TypePrefixMask = 0xf0000000;
        private const uint FileEntryPrefix = 0x00000000;
        private const uint DirEntryPrefix = 0x80000000;
        private const uint VDirEntryPrefix = 0xc0000000;

        private RuntimeFileNodeDescriptor[]? m_Files;
        private RuntimeDirectoryNode[]? m_Dirs;
        private FragmentNodeDescriptor[]? m_VDirs;

        /// <remarks>
        /// Subtree never has different explicit path.
        /// </remarks>
        public string? ExplicitDepotPath => null;

        public RuntimeDirectoryNode(string? name)
        {
            m_Name = name;
        }

        // Interface
        public string Name => m_Name;
        public uint? ID => null;

        /// <summary>
        /// First changelist the information is guaranteed to be valid for.
        /// </summary>
        public ulong ValidSinceChangelist => throw new NotImplementedException();

        internal RuntimeDirectoryNode FindChildByPath(ITmpCsRequestContext context, ObjectName[] segments, int index, Source source, ILogger logger)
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
                    // TODO: Do I want to use the ON/CON within the child?
                    var dirX = FromDescriptor(nameBuilder, descriptor.Dirs[index]);

                    // Here I'm just replacing as the data is not expected to be invalid at this point (so no duplicates etc.)
                    node.m_Children2[name.Original] = (uint)index | DirEntryPrefix;
                    node.m_Dirs[index] = dirX;
                }
            }

            if (descriptor.Files != null)
            {
                node.m_Files = descriptor.Files;

                for (int index = 0; index < descriptor.Files.Length; ++index)
                {
                    var name = nameBuilder.GetCanonicName(descriptor.Files[index].Name);

                    node.m_Children2[name.Original] = (uint)index | FileEntryPrefix;
                }
            }

            if (descriptor.VDirs != null)
            {
                node.m_VDirs = descriptor.VDirs;

                for (int index = 0; index < descriptor.VDirs.Length; ++index)
                {
                    var name = nameBuilder.GetCanonicName(descriptor.VDirs[index].Name);

                    node.m_Children2[name.Original] = (uint)index | VDirEntryPrefix;
                }
            }

            return node;
        }

        internal RuntimeFileNode? FindFileByName(ObjectName segment)
        {
            //if (m_Children.TryGetValue(segment, out RuntimeNodeBase child) == false)
            //{
            //    return null;
            //}

            //if (child is not RuntimeFileNode childFile)
            //{
            //    return null;
            //}

            //return childFile;

            if (m_Children2.TryGetValue(segment, out uint childIdx) == false)
            {
                // TODO: This should fail somehow...
                return null;
            }

            if ((childIdx & TypePrefixMask) != FileEntryPrefix)
            {
                // TODO: This should fail somehow...
                return null;
            }

            var file = m_Files[(int)(childIdx & ~TypePrefixMask)];

            return new(file.Name, file.Path, file.Version);
        }
    }
}
