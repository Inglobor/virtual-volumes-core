using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    class TreeAssemblyDirectoryNode4 : INodeEntry4Base
    {
        public ReadOnlyMemory<char> Name { get; init; }

        public TreeAssemblyDirectoryNode4(ReadOnlyMemory<char> depotPath)
        {
            DepotPath = depotPath;

            int lastSlash = depotPath.Span.LastIndexOf('/');
            ReadOnlyMemory<char> dirName = depotPath.Slice(lastSlash + 1);

            Name = dirName;
        }
        public ReadOnlyMemory<char> DepotPath
        {
            get; init;
        }

        public Dictionary<ReadOnlyMemory<char>, IFileNodeEntry3> Files { get; set; }
        public Dictionary<ReadOnlyMemory<char>, TreeAssemblyDirectoryNode4> Dirs { get; set; }

        internal DirNodeEntry2 Resolve()
        {
            DirNodeEntry2 node = new(DepotPath.ToString()) { Name = Name.ToString() };

            if (Files != null)
            {
                foreach (var file in Files)
                {
                    node.Children1[file.Value.Name!] = file.Value;
                }
            }

            if (Dirs != null)
            {
                foreach (var dir in Dirs)
                {
                    if (Files == null || Files.ContainsKey(dir.Key) == false)
                    {
                        DirNodeEntry2 newDir = dir.Value.Resolve();

                        node.Children1[newDir.Name!] = newDir;
                    }
                    else
                    {
                        ulong latestChange = dir.Value.GetLastChange();

                        if (latestChange > Files[dir.Key].Changelist)
                        {
                            DirNodeEntry2 newDir = dir.Value.Resolve();

                            node.Children1[newDir.Name!] = newDir;
                        }
                        // else keep the file
                    }
                }
            }

            return node;
        }

        private ulong GetLastChange()
        {
            ulong latestChange = 0;

            if (Files != null)
            {
                foreach (var file in Files)
                {
                    latestChange = Math.Max(latestChange, file.Value.Changelist);
                }
            }

            if (Dirs != null)
            {
                foreach (var dir in Dirs)
                {
                    latestChange = Math.Max(latestChange, dir.Value.GetLastChange());
                }
            }

            return latestChange;
        }
    }
}
