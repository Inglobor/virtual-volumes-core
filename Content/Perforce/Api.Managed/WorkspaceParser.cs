using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

using WW.Common.IO;
using WW.VV.Common;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    internal class WorkspaceFileRecordHandler
    {
        public readonly PInvoke.HandleWorkspaceFileRecordCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        public readonly PInvoke.IsCancelledCallback IsCancelledCallback;
        private readonly IntPtr IsCancelledCallbackFnPtr;

        public const string Fields = "depotFile, clientFile, headAction, headType, headRev, headChange, headTime, headModTime, fileSize";

        private CancellationToken m_Token;

        public WorkspaceFileRecordHandler(CancellationToken token)
        {
            m_Token = token;

            _onBufferReadyInst = new PInvoke.HandleWorkspaceFileRecordCallback(OnRecordReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);

            IsCancelledCallback = new PInvoke.IsCancelledCallback(OnIsCancelled);
            IsCancelledCallbackFnPtr = Marshal.GetFunctionPointerForDelegate(IsCancelledCallback);
        }

        private int OnIsCancelled()
        {
            return m_Token.IsCancellationRequested ? 1 : 0;
        }

        void OnRecordReady(string depotPath, string? logicalPath, uint logicalPathOffset, uint action, uint fileType, uint revision, uint changeList, ulong clTime, ulong modTime, ulong fileSize)
        {
            m_Files.Add(new WorkspaceFileNode(logicalPath, logicalPathOffset, depotPath, (ChangeType) action, (FileTypeFlags) fileType, fileSize, revision, changeList, clTime, modTime));
        }
        
        public bool GetContent(out DepotDirectoryNode? node)
        {
            node = null;

            Dictionary<ReadOnlyMemory<char>, DepotDirectoryNode> dirs = new(MemoryEqualityComparer<char>.Instance);

            Stack<ReadOnlyMemory<char>> dirsToProcess = new();

            foreach (var file in m_Files)
            {
                int lastSlash = file.LogicalPath.Span.LastIndexOf('/');

                ReadOnlyMemory<char> dirPath = (lastSlash == -1) ? ReadOnlyMemory<char>.Empty : file.LogicalPath.Slice(0, lastSlash);

                if (dirs.TryGetValue(dirPath, out DepotDirectoryNode? dirNode) == false)
                {
                    int lastDirSlash = dirPath.Span.LastIndexOf('/');
                    ReadOnlyMemory<char> dirName = dirPath.Slice(lastDirSlash + 1);

                    dirNode = dirs[dirPath] = new DepotDirectoryNode(dirName.ToString());
                    dirsToProcess.Push(dirPath);
                }

                dirNode.Add(file);
            }

            // Go through each dir entry and insert it in its parent; add if necessary
            DepotDirectoryNode? root = null;

            while (dirsToProcess.Any())
            {
                ReadOnlyMemory<char> dir = dirsToProcess.Pop();

                if (dir.Length == 0)
                {
                    root = dirs[dir];
                }
                else
                {
                    ReadOnlySpan<char> parentDirPath0 = PathExt.GetLogicalParentName(dir.Span);
                    ReadOnlyMemory<char> parentDirPath = dir.Slice(0, parentDirPath0.Length);
                    // ReadOnlyMemory<char> dirName = parentDirPath.Length > 0 ? dir.Slice(parentDirPath.Length + 1) : dir;

                    if (dirs.TryGetValue(parentDirPath, out DepotDirectoryNode? parentDir) == false)
                    {
                        int lastDirSlash = parentDirPath.Span.LastIndexOf('/');
                        ReadOnlyMemory<char> parentDirName = parentDirPath.Slice(lastDirSlash + 1);

                        parentDir = dirs[parentDirPath] = new DepotDirectoryNode(parentDirName.ToString());
                        dirsToProcess.Push(parentDirPath);
                    }

                    parentDir.Add(dirs[dir]);
                }
            }

            node = root;

            return true;
        }

        private readonly List<WorkspaceFileNode> m_Files = new();
    }
}
