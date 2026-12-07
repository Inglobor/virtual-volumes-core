using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

using WW.Common.IO;

namespace WW.VV.Content.Perforce.Api.Managed
{
    internal class WorkspaceContentSizesResponseParser
    {
        public readonly PInvoke.HandleStandardContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private List<string> m_ParseErrors = new();
        public bool HasParseErrors => m_ParseErrors.Any();

        private Regex m_Matcher = new("^(.*)#([0-9]+)\\s([0-9]+)\\sbytes\\s$");

        public WorkspaceContentSizesResponseParser()
        {
            _onBufferReadyInst = new PInvoke.HandleStandardContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

        void OnBufferReady(string content)
        {
            if (m_Matcher.IsMatch(content) == false)
            {
                m_ParseErrors.Add(content);

                return;
            }

            Match match = m_Matcher.Match(content);

            m_Files.Add(new() { DepotFile = match.Groups[1].Value, HeadRev = match.Groups[2].Value, FileSize = match.Groups[3].Value });
        }
        public bool GetContent(out DirNodeEntry2? node)
        {
            node = null;

            // I have a set of files which I need to turn into a tree with root correspondning to `m_RootPath`

            // Special case: I'm enumerating the file itself -- file path is empty and there's just one entry - create file entry...

            // Else proper subtree, order them and insert? Or don't order them and just insort? Or just get the dir prefix and create node for it?
            Dictionary<string, TreeAssemblyDirectoryNode> dirs = new();
            Stack<string> dirsToProcess = new();

            foreach (var file in m_Files)
            {
#warning TODO: Perf!!!
                string dirPath = PathExt.GetLogicalParentName(file.DepotFile)?.Replace("\\", "/");

                if (dirPath == null)
                {
                    throw new NotImplementedException();
                }

                string fileName = (dirPath.Length > 0 ? file.DepotFile.Substring(dirPath.Length + 1) : file.DepotFile).Trim('/');

                Debug.Assert(fileName == null || (fileName.Contains('/') == false && fileName.Contains('\\') == false));

                if (dirs.TryGetValue(dirPath, out TreeAssemblyDirectoryNode dirNode) == false)
                {
                    dirNode = dirs[dirPath] = new TreeAssemblyDirectoryNode(dirPath);
                    dirsToProcess.Push(dirPath);
                }

                FileNodeEntry2? fileNode = file.ToFileNodeEntry3();

                if (fileNode != null)
                {
                    dirNode.Files[fileName] = fileNode;
                }
                else
                {
                    return false;
                }
            }

            // Go through each dir entry and insert it in its parent; add if necessary
            TreeAssemblyDirectoryNode? root = null;

            while (dirsToProcess.Any())
            {
                string dir = dirsToProcess.Pop();

                if (dir.Length == 0)
                {
                    root = dirs[dir];
                }
                else
                {
#warning TODO: Perf!!!
                    string parentDirPath = PathExt.GetLogicalParentName(dir)?.Replace("\\", "/");
                    string dirName = (parentDirPath.Length > 0 ? dir.Substring(parentDirPath.Length + 1) : dir).Trim('/');

                    Debug.Assert(dirName == null || (dirName.Contains('/') == false && dirName.Contains('\\') == false));

                    if (dirs.TryGetValue(parentDirPath, out TreeAssemblyDirectoryNode parentDir) == false)
                    {
                        parentDir = dirs[parentDirPath] = new TreeAssemblyDirectoryNode(parentDirPath);
                        dirsToProcess.Push(parentDirPath);
                    }

                    parentDir.Dirs[dirName] = dirs[dir];
                }
            }

            node = root?.Resolve();

            return true;
        }

        private List<FileNodeParseEntry> m_Files = new();
    }
}
