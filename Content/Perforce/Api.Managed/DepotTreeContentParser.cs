using System.Diagnostics;
using System.Runtime.InteropServices;

using WW.Common.IO;
using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    internal class DepotTreeContentParser
    {
        public readonly PInvoke.HandleStandardContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private List<string> m_WriteStream = new();

        public const string Fields = "streamFile, depotFile, headAction, headType, headRev, headChange, headTime, headModTime, fileSize";
        
        private List<string> m_ParseErrors = new();
        public bool HasParseErrors => m_ParseErrors.Any();

        public DepotTreeContentParser(string rootPath)
        {
            _onBufferReadyInst = new PInvoke.HandleStandardContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);

            m_RootPath = rootPath;

            if ((m_RootPath.Length > 0) && (m_RootPath.EndsWith('/') == false))
            {
                m_RootPath += "/";
            }
        }

        private readonly string m_RootPath;

        void OnBufferReady(string content)
        {
            m_WriteStream.Add(content);

            if (string.IsNullOrWhiteSpace(content))
            {
                // Content separator, finish dir/file record
                FlushCurrentObject();

                return;
            }

            // TODO: check/assume the field starts with '...' and don't split this part
            int firstSpace = content.IndexOf(' ');

            if (firstSpace == -1)
            {
                m_ParseErrors.Add($"Could not space-split input string '{content}'");
                
                return;
            }

            // TODO Use Span directly - Target C# upgrade needed
            var head = content.AsSpan(0, firstSpace).ToString();

            // TODO use span maybe? Parse target value directly?
            var tail = content.AsSpan(firstSpace + 1).ToString();

            switch (head)
            {
                case "depotFile":
                    GetCurrentFileNodeEntry().DepotFile = tail.Substring(m_RootPath.Length);
                    return;

                case "headAction":
                    GetCurrentFileNodeEntry().HeadAction = tail;
                    return;

                case "headType":
                    GetCurrentFileNodeEntry().HeadType = tail;
                    return;

                case "headRev":
                    GetCurrentFileNodeEntry().HeadRev = tail;
                    return;

                case "headChange":
                    GetCurrentFileNodeEntry().HeadChange = tail;
                    return;

                case "headTime":
                    GetCurrentFileNodeEntry().HeadTime = tail;
                    return;

                case "headModTime":
                    GetCurrentFileNodeEntry().HeadModTime = tail;
                    return;

                case "fileSize":
                    GetCurrentFileNodeEntry().FileSize = tail;
                    return;

                default:
                    m_ParseErrors.Add(string.Format("Could not parse input string '{content}': unexpected field type", content));

                    return;
            }
        }
        private void FlushCurrentObject()
        {
            FlushCurrentFile();
        }
        private void FlushCurrentFile()
        {
            if (m_CurrentFileEntry != null)
            {
                m_Files.Add(m_CurrentFileEntry);
                m_CurrentFileEntry = null;
            }
        }

        public bool GetShelveContent(out DirNodeEntry2? node)
        {
            node = null;

            FlushCurrentObject();

            // I have a set of files which I need to turn into a tree with root correspondning to `m_RootPath`

            // Special case: I'm enumerating the file itself -- file path is empty and there's just one entry - create file entry...

            // Else proper subtree, order them and insert? Or don't order them and just insort? Or just get the dir prefix and create node for it?
            Dictionary<string, TreeAssemblyDirectoryNode> dirs = new();
            Stack<string> dirsToProcess = new();

            foreach (var file in m_Files)
            {
#warning TODO: Perf!!!
                string dirPath = Path.GetDirectoryName(file.DepotFile)?.Replace("\\", "/");

                if (dirPath == null)
                {
                    throw new NotImplementedException();
                }

                string fileName = dirPath.Length > 0 ? file.DepotFile.Substring(dirPath.Length + 1) : file.DepotFile;

                Debug.Assert(fileName == null || (fileName.Contains('/') == false && fileName.Contains('\\') == false));

                if (dirs.TryGetValue(dirPath, out TreeAssemblyDirectoryNode dirNode) == false)
                {
                    dirNode = dirs[dirPath] = new TreeAssemblyDirectoryNode(dirPath);
                    dirsToProcess.Push(dirPath);
                }

                FileNodeEntry2? fileNode = file.ToShelveFileNodeEntry();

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
                    string parentDirPath = Path.GetDirectoryName(dir)?.Replace("\\", "/");
                    string dirName = parentDirPath.Length > 0 ? dir.Substring(parentDirPath.Length + 1) : dir;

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

        private FileNodeParseEntry GetCurrentFileNodeEntry()
        {
            if (m_CurrentFileEntry == null)
            {
                m_CurrentFileEntry = new();
            }

            return m_CurrentFileEntry;
        }

        private FileNodeParseEntry? m_CurrentFileEntry;
        private List<FileNodeParseEntry> m_Files = new();
    }

    internal class DepotFileRecordHandler
    {
        public readonly PInvoke.HandleDepotFileRecordCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        public readonly PInvoke.IsCancelledCallback IsCancelledCallback;
        private readonly IntPtr IsCancelledCallbackFnPtr;

        public const string Fields = "depotFile, headAction, headType, headRev, headChange, headTime, headModTime, fileSize";

        private CancellationToken m_Token;

        public DepotFileRecordHandler(CancellationToken token)
        {
            m_Token = token;

            _onBufferReadyInst = new PInvoke.HandleDepotFileRecordCallback(OnRecordReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);

            IsCancelledCallback = new PInvoke.IsCancelledCallback(OnIsCancelled);
            IsCancelledCallbackFnPtr = Marshal.GetFunctionPointerForDelegate(IsCancelledCallback);
        }

        private int OnIsCancelled()
        {
            return m_Token.IsCancellationRequested ? 1 : 0;
        }

        void OnRecordReady(string depotSubPath, uint action, uint fileType, uint revision, uint changeList, ulong clTime, ulong modTime, ulong fileSize)
        {
            m_Files.Add(new DepotFileNode(depotSubPath, (ChangeType)action, (FileTypeFlags) fileType, fileSize, revision, changeList, clTime, modTime));
        }

        public bool GetContent(out DepotDirectoryNode? node)
        {
            node = null;

            Dictionary<ReadOnlyMemory<char>, DepotDirectoryNode> dirs = new(MemoryEqualityComparer<char>.Instance);

            Stack<ReadOnlyMemory<char>> dirsToProcess = new();

            foreach (var file in m_Files)
            {
                int lastSlash = file.DepotPath.AsSpan().LastIndexOf('/');
                ReadOnlyMemory<char> dirPath = (lastSlash == -1) ? ReadOnlyMemory<char>.Empty : file.DepotPath.AsMemory().Slice(0, lastSlash);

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

        internal void GetContent(out List<FileNodeEntry>? files)
        {
            files = m_Files.Select(f => new FileNodeEntry(f.DepotPath, f.Change, f.TypeFlags, f.FileSize, f.FileRevision, f.Changelist, f.ChangelistTime, f.FileChangeTime)).ToList();
        }

        private readonly List<DepotFileNode> m_Files = new();
    }

    internal class StreamFileRecordHandler
    {
        public readonly PInvoke.HandleStreamFileRecordCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        public readonly PInvoke.IsCancelledCallback IsCancelledCallback;
        private readonly IntPtr IsCancelledCallbackFnPtr;

        public const string Fields = "streamFile, depotFile, headAction, headType, headRev, headChange, headTime, headModTime, fileSize";

        private CancellationToken m_Token;

        public StreamFileRecordHandler(CancellationToken token)
        {
            m_Token = token;

            _onBufferReadyInst = new PInvoke.HandleStreamFileRecordCallback(OnRecordReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);

            IsCancelledCallback = new PInvoke.IsCancelledCallback(OnIsCancelled);
            IsCancelledCallbackFnPtr = Marshal.GetFunctionPointerForDelegate(IsCancelledCallback);
        }

        private int OnIsCancelled()
        {
            return m_Token.IsCancellationRequested ? 1 : 0;
        }

        void OnRecordReady(string streamPath, string depotPath, uint action, uint fileType, uint revision, uint changeList, ulong clTime, ulong modTime, ulong fileSize)
        {
            m_Files.Add(new StreamFileNode(depotPath, streamPath, (ChangeType) action, (FileTypeFlags) fileType, fileSize, revision, changeList, clTime, modTime));
        }

        public bool GetContent(out DepotDirectoryNode? node)
        {
            node = null;

            Dictionary<ReadOnlyMemory<char>, DepotDirectoryNode> dirs = new(MemoryEqualityComparer<char>.Instance);

            Stack<ReadOnlyMemory<char>> dirsToProcess = new();

            foreach (var file in m_Files)
            {
                int lastSlash = file.StreamPath.AsSpan().LastIndexOf('/');
                ReadOnlyMemory<char> dirPath = (lastSlash == -1) ? ReadOnlyMemory<char>.Empty : file.StreamPath.AsMemory().Slice(0, lastSlash);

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

        internal void GetContent(out List<NamedFileNodeEntry>? files)
        {
#warning TODO: This needs to accept the stream path as well - as "structural path". Or perhaps _at least_ the "name"? Assuming this represents flat set of files in directory?

            files = m_Files.Select(f => new NamedFileNodeEntry(f.DepotPath, f.Name, f.Change, f.TypeFlags, f.FileSize, f.FileRevision, f.Changelist, f.ChangelistTime, f.FileChangeTime)).ToList();
        }

        private readonly List<StreamFileNode> m_Files = new();
    }


    internal class DepotDirRecordHandler
    {
        public readonly PInvoke.HandleDepotDirRecordCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        public readonly PInvoke.IsCancelledCallback IsCancelledCallback;
        private readonly IntPtr IsCancelledCallbackFnPtr;

        private CancellationToken m_Token;

        public DepotDirRecordHandler(CancellationToken token)
        {
            m_Token = token;

            _onBufferReadyInst = new PInvoke.HandleDepotDirRecordCallback(OnRecordReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);

            IsCancelledCallback = new PInvoke.IsCancelledCallback(OnIsCancelled);
            IsCancelledCallbackFnPtr = Marshal.GetFunctionPointerForDelegate(IsCancelledCallback);
        }

        private int OnIsCancelled()
        {
            return m_Token.IsCancellationRequested ? 1 : 0;
        }

        void OnRecordReady(string streamSubPath, string depotPath)
        {
            m_Dirs.Add(new DepotDirNode(streamSubPath, depotPath));
        }

        internal void GetContent(out List<DirNodeEntry>? dirs)
        {
            dirs = m_Dirs.Select(d => new DirNodeEntry(d.StreamSubPath, d.DepotPath)).ToList();
        }

        private readonly List<DepotDirNode> m_Dirs = new();
    }

    class DepotDirNode
    {
        public DepotDirNode(string streamSubPath, string depotPath)
        {
            StreamSubPath = streamSubPath;
            DepotPath = depotPath;
        }

        public string StreamSubPath { get; }
        public string DepotPath { get; }
    }

    internal class DepotFileSizeRecordHandler
    {
        public readonly PInvoke.HandleDepotFileSizeRecordCallback _onRecordReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        public readonly PInvoke.IsCancelledCallback IsCancelledCallback;
        private readonly IntPtr IsCancelledCallbackFnPtr;

        private CancellationToken m_Token;

        public DepotFileSizeRecordHandler(CancellationToken token)
        {
            m_Token = token;

            _onRecordReadyInst = new PInvoke.HandleDepotFileSizeRecordCallback(OnRecordReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onRecordReadyInst);

            IsCancelledCallback = new PInvoke.IsCancelledCallback(OnIsCancelled);
            IsCancelledCallbackFnPtr = Marshal.GetFunctionPointerForDelegate(IsCancelledCallback);
        }

        private int OnIsCancelled()
        {
            return m_Token.IsCancellationRequested ? 1 : 0;
        }

        void OnRecordReady(string depotPath, uint revision, ulong fileSize)
        {
#warning I should not even be passing change type and file flags in there (memory? serialization?)
            m_Files.Add(new DepotFileNode(depotPath, ChangeType.Unknown, FileTypeFlags.Undefined, fileSize, revision, 0, 0, 0));
        }

        public bool GetContent(out DirNodeEntry2? node)
        {
            node = null;

            MemoryEqualityComparer<char> comparer = new();
            Dictionary<ReadOnlyMemory<char>, TreeAssemblyDirectoryNode4> dirs = new(comparer);

            Stack<ReadOnlyMemory<char>> dirsToProcess = new();

            foreach (var file in m_Files)
            {
                int lastSlash = file.DepotPath.AsSpan().LastIndexOf('/');

                ReadOnlyMemory<char> dirPath = (lastSlash == -1) ? ReadOnlyMemory<char>.Empty : file.DepotPath.AsMemory().Slice(0, lastSlash);
                ReadOnlyMemory<char> fileName = dirPath.Length > 0 ? file.DepotPath.AsMemory().Slice(dirPath.Length + 1) : file.DepotPath.AsMemory();

                if (dirs.TryGetValue(dirPath, out TreeAssemblyDirectoryNode4? dirNode) == false)
                {
                    dirNode = dirs[dirPath] = new TreeAssemblyDirectoryNode4(dirPath);
                    dirsToProcess.Push(dirPath);
                }

                if (dirNode.Files == null)
                {
                    dirNode.Files = new();
                }

                dirNode.Files[fileName] = file;
            }

            // Go through each dir entry and insert it in its parent; add if necessary
            TreeAssemblyDirectoryNode4? root = null;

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
                    ReadOnlyMemory<char> dirName = parentDirPath.Length > 0 ? dir.Slice(parentDirPath.Length + 1) : dir;

                    if (dirs.TryGetValue(parentDirPath, out TreeAssemblyDirectoryNode4? parentDir) == false)
                    {
                        parentDir = dirs[parentDirPath] = new TreeAssemblyDirectoryNode4(parentDirPath);
                        dirsToProcess.Push(parentDirPath);
                    }

                    if (parentDir.Dirs == null)
                    {
                        parentDir.Dirs = new();
                    }

                    parentDir.Dirs[dirName] = dirs[dir];
                }
            }

            node = root?.Resolve();

            return true;
        }

        public bool GetContent(out DepotDirectoryNode? node)
        {
            node = null;

            Dictionary<ReadOnlyMemory<char>, DepotDirectoryNode> dirs = new(MemoryEqualityComparer<char>.Instance);

            Stack<ReadOnlyMemory<char>> dirsToProcess = new();

            foreach (var file in m_Files)
            {
                int lastSlash = file.DepotPath.AsSpan().LastIndexOf('/');
                ReadOnlyMemory<char> dirPath = (lastSlash == -1) ? ReadOnlyMemory<char>.Empty : file.DepotPath.AsMemory().Slice(0, lastSlash);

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

        private List<DepotFileNode> m_Files = new();
    }
}
