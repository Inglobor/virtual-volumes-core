using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    class TreeAssemblyDirectoryNode : INodeEntry3Base
    {
        public string? Name { get; init; }

        public ReadOnlyMemory<char>? Name2 => Name?.AsMemory();

        public TreeAssemblyDirectoryNode(string depotPath)
        {
            DepotPath = depotPath;

            int lastSlash = depotPath.LastIndexOf('/');
            string dirName = depotPath.Substring(lastSlash + 1);

            Name = dirName;
        }
        public string? DepotPath
        {
            get; init;
        }

        public Dictionary<string, IFileNodeEntry3> Files { get; init; } = new();
        public Dictionary<string, TreeAssemblyDirectoryNode> Dirs { get; init; } = new();

        internal DirNodeEntry2 Resolve()
        {
            DirNodeEntry2 node = new(DepotPath) { Name = Name };

            foreach (var file in Files)
            {
                node.Children1[file.Key] = file.Value;
            }

            foreach (var dir in Dirs)
            {
                if (Files.ContainsKey(dir.Key) == false)
                {
                    node.Children1[dir.Key] = dir.Value.Resolve();
                }
                else
                {
                    ulong latestChange = dir.Value.GetLastChange();

                    if (latestChange > Files[dir.Key].Changelist)
                    {
                        node.Children1[dir.Key] = dir.Value.Resolve();
                    }
                    // else keep the file
                }
            }

            return node;
        }

        private ulong GetLastChange()
        {
            ulong latestChange = 0;

            foreach (var file in Files)
            {
                latestChange = Math.Max(latestChange, file.Value.Changelist);
            }

            foreach (var dir in Dirs)
            {
                latestChange = Math.Max(latestChange, dir.Value.GetLastChange());
            }

            return latestChange;
        }
    }
}
