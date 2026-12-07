using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Formats.Tar;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using WW.Common.IO;
using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    internal class StdOutHelper
    {
        public readonly PInvoke.HandleRevContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private List<string> m_WriteStream = new();

        public StdOutHelper()
        {
            _onBufferReadyInst = new PInvoke.HandleRevContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

        PInvoke.ApiResult OnBufferReady(string content, out uint revisionNumber)
        {
            m_WriteStream.Add(content);

            Regex successMatcher = new Regex(@"^Change\s(\d+)\son\s.*$");
            var match = successMatcher.Match(content);

            if (match.Success)
            {
                revisionNumber = uint.Parse(match.Groups[1].Value);

                return PInvoke.ApiResult.Success;
            }

            successMatcher = new Regex(@"^change\s(\d+)$");
            match = successMatcher.Match(content);

            if (match.Success)
            {
                revisionNumber = uint.Parse(match.Groups[1].Value);

                return PInvoke.ApiResult.Success;
            }

            revisionNumber = 0;

            return PInvoke.ApiResult.Error;
        }
    }
    internal class AnyStdOutHelper
    {
        public readonly PInvoke.HandleStandardContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private List<string> m_WriteStream = new();

        public const string Fields = "depotFile, headAction, headType, headRev, headChange, headTime, headModTime, fileSize";
        public const string FieldsWithDir = "depotFile, headAction, headType, headRev, headChange, headTime, headModTime, fileSize, dir";

        private List<string> m_ParseErrors = new();
        public bool HasParseErrors => m_ParseErrors.Any();

        public AnyStdOutHelper()
        {
            _onBufferReadyInst = new PInvoke.HandleStandardContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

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
                case "dir":
                    GetCurrentDirNodeEntry().DepotPath = tail;
                    return;

                case "streamDir":
                    GetCurrentDirNodeEntry().DepotPath = tail;
                    return;

                case "depotFile":
                    GetCurrentFileNodeEntry().DepotFile = tail;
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
            FlushCurrentDir();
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
        private void FlushCurrentDir()
        {
            if (m_CurrentDirEntry != null)
            {
                m_Dirs.Add(m_CurrentDirEntry);
                m_CurrentDirEntry = null;
            }
        }

        public bool GetContent(out List<NamedFileNodeEntry> files, out List<DirNodeEntry> dirs)
        {
            FlushCurrentObject();

            files = new List<NamedFileNodeEntry>(m_Files.Count);
            dirs = new List<DirNodeEntry>(m_Dirs.Count);

            foreach (var file in m_Files)
            {
                var entry = file.ToFileNodeEntryN();

                if (entry == null)
                {
                    return false;
                }

                files.Add(entry);
            }

            foreach (var dir in m_Dirs)
            {
                var entry = dir.ToDirNodeEntry();

                if (entry == null)
                {
                    return false;
                }

                dirs.Add(entry);
            }

            return (HasParseErrors == false);
        }

        private DirNodeParseEntry GetCurrentDirNodeEntry()
        {
            FlushCurrentFile();

            if (m_CurrentDirEntry == null)
            {
                m_CurrentDirEntry = new();
            }

            return m_CurrentDirEntry;
        }

        private FileNodeParseEntry GetCurrentFileNodeEntry()
        {
            FlushCurrentDir();

            if (m_CurrentFileEntry == null)
            {
                m_CurrentFileEntry = new();
            }

            return m_CurrentFileEntry;
        }


        private DirNodeParseEntry? m_CurrentDirEntry;
        private FileNodeParseEntry? m_CurrentFileEntry;

        private List<DirNodeParseEntry> m_Dirs = new();
        private List<FileNodeParseEntry> m_Files = new();
    }

    internal class WorkspaceFileHelper
    {
        public readonly PInvoke.HandleStandardContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private List<string> m_WriteStream = new();

        public const string Fields = "depotFile, headAction, headType, headRev, headChange, headTime, headModTime, fileSize, dir";

        private List<string> m_ParseErrors = new();
        public bool HasParseErrors => m_ParseErrors.Any();

        public WorkspaceFileHelper()
        {
            _onBufferReadyInst = new PInvoke.HandleStandardContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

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
                case "dir":
                    GetCurrentDirNodeEntry().DepotPath = tail;
                    return;

                case "depotFile":
                    GetCurrentFileNodeEntry().DepotFile = tail;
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
            FlushCurrentDir();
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
        private void FlushCurrentDir()
        {
            if (m_CurrentDirEntry != null)
            {
                m_Dirs.Add(m_CurrentDirEntry);
                m_CurrentDirEntry = null;
            }
        }

        public bool GetContent(out List<FileNodeEntry> files, out List<DirNodeEntry> dirs)
        {
            FlushCurrentObject();

            files = new List<FileNodeEntry>(m_Files.Count);
            dirs = new List<DirNodeEntry>(m_Dirs.Count);

            foreach (var file in m_Files)
            {
                var entry = file.ToFileNodeEntry();

                if (entry == null)
                {
                    return false;
                }

                files.Add(entry);
            }

            foreach (var dir in m_Dirs)
            {
                var entry = dir.ToDirNodeEntry();

                if (entry == null)
                {
                    return false;
                }

                dirs.Add(entry);
            }

            return (HasParseErrors == false);
        }

        private DirNodeParseEntry GetCurrentDirNodeEntry()
        {
            FlushCurrentFile();

            if (m_CurrentDirEntry == null)
            {
                m_CurrentDirEntry = new();
            }

            return m_CurrentDirEntry;
        }

        private FileNodeParseEntry GetCurrentFileNodeEntry()
        {
            FlushCurrentDir();

            if (m_CurrentFileEntry == null)
            {
                m_CurrentFileEntry = new();
            }

            return m_CurrentFileEntry;
        }


        private DirNodeParseEntry? m_CurrentDirEntry;
        private FileNodeParseEntry? m_CurrentFileEntry;

        private List<DirNodeParseEntry> m_Dirs = new();
        private List<FileNodeParseEntry> m_Files = new();
    }

    internal class WorkspaceDirHelper
    {
        public readonly PInvoke.HandleStandardContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private List<string> m_ParseErrors = new();
        public bool HasParseErrors => m_ParseErrors.Any();

        public WorkspaceDirHelper()
        {
            _onBufferReadyInst = new PInvoke.HandleStandardContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

        void OnBufferReady(string content)
        {
// #error For some reason tagged output does not work for me right now, re-using connection or such?
            if (string.IsNullOrWhiteSpace(content))
            {
                // Content separator, finish dir/file record
                FlushCurrentObject();

                return;
            }

            GetCurrentDirNodeEntry().DepotPath = content;
            FlushCurrentDir();
        }
        private void FlushCurrentObject()
        {
            FlushCurrentDir();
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
        private void FlushCurrentDir()
        {
            if (m_CurrentDirEntry != null)
            {
                m_Dirs.Add(m_CurrentDirEntry);
                m_CurrentDirEntry = null;
            }
        }

        public bool GetContent(out List<FileNodeEntry> files, out List<DirNodeEntry> dirs)
        {
            FlushCurrentObject();

            files = new List<FileNodeEntry>(m_Files.Count);
            dirs = new List<DirNodeEntry>(m_Dirs.Count);

            foreach (var file in m_Files)
            {
                var entry = file.ToFileNodeEntry();

                if (entry == null)
                {
                    return false;
                }

                files.Add(entry);
            }

            foreach (var dir in m_Dirs)
            {
                var entry = dir.ToDirNodeEntry();

                if (entry == null)
                {
                    return false;
                }

                dirs.Add(entry);
            }

            return (HasParseErrors == false);
        }

        private DirNodeParseEntry GetCurrentDirNodeEntry()
        {
            FlushCurrentFile();

            if (m_CurrentDirEntry == null)
            {
                m_CurrentDirEntry = new();
            }

            return m_CurrentDirEntry;
        }

        private FileNodeParseEntry GetCurrentFileNodeEntry()
        {
            FlushCurrentDir();

            if (m_CurrentFileEntry == null)
            {
                m_CurrentFileEntry = new();
            }

            return m_CurrentFileEntry;
        }


        private DirNodeParseEntry? m_CurrentDirEntry;
        private FileNodeParseEntry? m_CurrentFileEntry;

        private List<DirNodeParseEntry> m_Dirs = new();
        private List<FileNodeParseEntry> m_Files = new();
    }

    public class DirNodeParseEntry
    {
        private DirFields m_FieldsSeen = DirFields.None;
        private string? m_DepotPath;

        public bool IsComplete => m_FieldsSeen.HasFlag(DirFields.AllFields);

        public string? DepotPath
        {
            get { return m_DepotPath; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_DepotPath = value;
                m_FieldsSeen |= DirFields.Dir;
            }
        }

        public DirNodeEntry? ToDirNodeEntry()
        {
            if (m_FieldsSeen != DirFields.AllFields)
            {
                return null;
            }

            return new DirNodeEntry(m_DepotPath!);
        }

        public override string ToString()
        {
            return m_DepotPath ?? String.Empty;
        }
    }
    public class NodeEntry2Base: INodeEntry3Base
    {
        public string? Name
        {
            get; init;
        }
        public ReadOnlyMemory<char>? Name2 => Name?.AsMemory();
    }

    public class DirNodeEntry2 : NodeEntry2Base, IDirNodeEntry3
    {
        public DirNodeEntry2(string depotPath)
        {
            DepotPath = depotPath;
        }
        public string? DepotPath
        {
            get; init;
        }

        public Dictionary<string, INodeEntry3Base> Children1 { get; init; } = new();

        public IDictionary<string, INodeEntry3Base> Children => Children1;

    }

    public class DepotDirectoryNode: INodeEntryBase4, IDepotDirectoryNode4
    {
        public IList<INodeEntryBase4> Children => m_Children;

        public string Name { get; init; }

        private List<INodeEntryBase4> m_Children { get; init; } = new();

        public DepotDirectoryNode(string name)
        {
            Name = name;
        }

        string? INodeEntryBase4.NameString => Name;
        ReadOnlyMemory<char>? INodeEntryBase4.Name => Name.AsMemory();

        internal void Add(INodeEntryBase4 entry)
        {
            m_Children.Add(entry);
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public class FileNodeEntry2 : NodeEntry2Base, IFileNodeEntry3
    {
        public FileNodeEntry2(string depotPath, ChangeType change, FileTypeFlags sizeType, ulong fileSize, ulong fileRevision, ulong changelist, ulong changelistTime, ulong fileChangeTime, string? digest = null)
        {
            DepotPath = depotPath;
            Change = change;
            TypeFlags = sizeType;
            FileSize = fileSize;
            FileRevision = fileRevision;
            Changelist = changelist;
            ChangelistTime = changelistTime;
            FileChangeTime = fileChangeTime;
            Digest = digest;

            int lastSlash = depotPath.LastIndexOf('/');

            if (lastSlash == -1)
            {
                // throw new NotImplementedException();
            }

            string fileName = depotPath.Substring(lastSlash + 1);

            Name = fileName;
        }

        public string DepotPath { get; }
        public string? Digest { get; }
        public ChangeType Change { get; }
        public FileTypeFlags TypeFlags { get; }
        public ulong FileSize { get; }
        public ulong FileRevision { get; }
        public ulong Changelist { get; }
        public ulong ChangelistTime { get; }
        public ulong FileChangeTime { get; }
    }

    public class WorkspaceFileNode : IWorkspaceFileNode, IFileNodeEntry3, IFileNodeEntry4
    {
        public ReadOnlyMemory<char>? Name2 => Name?.AsMemory();

        public string Name { get; }
        public string DepotPath { get; }
        // public string? Digest { get; }
        public ChangeType Change { get; }
        public FileTypeFlags TypeFlags { get; }
        public ulong FileSize { get; }
        public ulong FileRevision { get; }
        public ulong Changelist { get; }
        public ulong ChangelistTime { get; }
        public ulong FileChangeTime { get; }

        private string? m_LogicalPath;

        public ReadOnlyMemory<char> LogicalPath { get; private set; }

        public string? NameString => Name;

        ReadOnlyMemory<char>? INodeEntryBase4.Name => Name2;

        public override string ToString()
        {
            return Name ?? String.Empty;
        }


        public WorkspaceFileNode(string logicalPath, string depotPath, ChangeType change, FileTypeFlags sizeType, ulong fileSize, ulong fileRevision, ulong changelist, ulong changelistTime, ulong fileChangeTime)
        {
            m_LogicalPath = logicalPath;
            LogicalPath = m_LogicalPath.AsMemory();

            DepotPath = depotPath;
            Change = change;
            TypeFlags = sizeType;
            FileSize = fileSize;
            FileRevision = fileRevision;
            Changelist = changelist;
            ChangelistTime = changelistTime;
            FileChangeTime = fileChangeTime;

            int lastSlash = depotPath.LastIndexOf('/');

            if (lastSlash == -1)
            {
                // throw new NotImplementedException();
            }

            string fileName = depotPath.Substring(lastSlash + 1);

            Name = fileName;

        }

        public WorkspaceFileNode(string? logicalPath, uint logicalPathOffset, string depotPath, ChangeType change, FileTypeFlags sizeType, ulong fileSize, ulong fileRevision, ulong changelist, ulong changelistTime, ulong fileChangeTime)
        {
            if (logicalPath != null)
            {
                m_LogicalPath = logicalPath;
                LogicalPath = m_LogicalPath.AsMemory();
            }
            else
            {
                LogicalPath = depotPath.AsMemory().Slice((int) logicalPathOffset);
            }

            DepotPath = depotPath;
            Change = change;
            TypeFlags = sizeType;
            FileSize = fileSize;
            FileRevision = fileRevision;
            Changelist = changelist;
            ChangelistTime = changelistTime;
            FileChangeTime = fileChangeTime;

            int lastSlash = depotPath.LastIndexOf('/');

            if (lastSlash == -1)
            {
                // throw new NotImplementedException();
            }

            string fileName = depotPath.Substring(lastSlash + 1);

            Name = fileName;

        }
    }

    public class DepotFileNode : IFileNodeEntry3, IFileNodeEntry4
    {
        public DepotFileNode(string depotPath, ChangeType change, FileTypeFlags sizeType, ulong fileSize, ulong fileRevision, ulong changelist, ulong changelistTime, ulong fileChangeTime, string? digest = null)
        {
            DepotPath = depotPath;
            Change = change;
            TypeFlags = sizeType;
            FileSize = fileSize;
            FileRevision = fileRevision;
            Changelist = changelist;
            ChangelistTime = changelistTime;
            FileChangeTime = fileChangeTime;
            Digest = digest;

            int lastSlash = depotPath.LastIndexOf('/');

            Name2 = depotPath.AsMemory().Slice(lastSlash + 1);
        }

#warning Next = figure out where do I use this one and replace it with memory
        public string? Name => Name2.ToString();
        public ReadOnlyMemory<char>? Name2 { get; }

        public string DepotPath { get; }
        public string? Digest { get; }
        public ChangeType Change { get; }
        public FileTypeFlags TypeFlags { get; }
        public ulong FileSize { get; }
        public ulong FileRevision { get; }
        public ulong Changelist { get; }
        public ulong ChangelistTime { get; }
        public ulong FileChangeTime { get; }

        public string? NameString => Name;

        ReadOnlyMemory<char>? INodeEntryBase4.Name => Name2;

        public override string ToString()
        {
            return Name ?? String.Empty;
        }
    }

    /// <summary>
    /// Stream-specific version of `DepotFileNode`.
    /// </summary>
    public class StreamFileNode : IFileNodeEntry3, IFileNodeEntry4
    {
        // TODO: Derive this from DepotFileNode

        public StreamFileNode(string depotPath, string streamPath, ChangeType change, FileTypeFlags sizeType, ulong fileSize, ulong fileRevision, ulong changelist, ulong changelistTime, ulong fileChangeTime, string? digest = null)
        {
            DepotPath = depotPath;
            Change = change;
            TypeFlags = sizeType;
            FileSize = fileSize;
            FileRevision = fileRevision;
            Changelist = changelist;
            ChangelistTime = changelistTime;
            FileChangeTime = fileChangeTime;
            Digest = digest;

            int lastSlash = depotPath.LastIndexOf('/');

            Name2 = depotPath.AsMemory().Slice(lastSlash + 1);

            StreamPath = streamPath;
        }

#warning Next = figure out where do I use this one and replace it with memory
        public string? Name => Name2.ToString();
        public ReadOnlyMemory<char>? Name2 { get; }

        /// <summary>
        /// Actual depot path of the file.
        /// </summary>
        public string DepotPath { get; }

        /// <summary>
        /// File path as mapped within the stream (including potential remapping). This path determines the structure on client side and is stream root-relative.
        /// </summary>
        public string StreamPath { get; }
        public string? Digest { get; }
        public ChangeType Change { get; }
        public FileTypeFlags TypeFlags { get; }
        public ulong FileSize { get; }
        public ulong FileRevision { get; }
        public ulong Changelist { get; }
        public ulong ChangelistTime { get; }
        public ulong FileChangeTime { get; }

        public string? NameString => Name;

        ReadOnlyMemory<char>? INodeEntryBase4.Name => Name2;

        public override string ToString()
        {
            return Name ?? String.Empty;
        }
    }


    [Flags]
    public enum FileFields
    {
        None = 0,
        DepotFile = 1,
        HeadAction = 2,
        HeadType = 4,
        HeadRev = 8,
        HeadChange = 16,
        HeadTime = 32,
        HeadModTime = 64,
        FileSize = 128,
        LogicalPath = 128,
        AllDeletedFileFields = DepotFile | HeadAction | HeadType | HeadRev | HeadChange | HeadTime | HeadModTime,
        AllFields = AllDeletedFileFields | FileSize,
        AllDeletedWorkspaceFileFields = AllDeletedFileFields | LogicalPath,
        AllWorkspaceFileFields = AllDeletedWorkspaceFileFields | FileSize,
    }

    [Flags]
    enum DirFields
    {
        None = 0,
        Dir = 1,
        AllFields = Dir,
    }

    internal class ContentSizesResponseParser
    {
        public readonly PInvoke.HandleStandardContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private List<string> m_ParseErrors = new();
        public bool HasParseErrors => m_ParseErrors.Any();

        private Regex m_Matcher = new("^(.*)#([0-9]+)\\s([0-9]+)\\sbytes\\s$");

        public ContentSizesResponseParser(string rootPath)
        {
            _onBufferReadyInst = new PInvoke.HandleStandardContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);

            m_RootPath = rootPath;

            if (m_RootPath.EndsWith('/') == false)
            {
                m_RootPath += "/";
            }
        }

        private readonly string m_RootPath;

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

    internal class PathKeyResponseParser
    {
        public readonly PInvoke.HandleLibraryFileRecordCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private List<string> m_ParseErrors = new();
        public bool HasParseErrors => m_ParseErrors.Any();

        private readonly ILogger m_Logger;

        public PathKeyResponseParser(ILogger logger)
        {
            m_Logger = logger;

            _onBufferReadyInst = new PInvoke.HandleLibraryFileRecordCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

        void OnBufferReady(string depotSubPath, string lbrFile, string lbrRev)
        {
            if (m_DepotPathsSeen.Add(depotSubPath))
            {
                m_Files.Add(new LibrarianFileParseEntry(depotSubPath, lbrFile, lbrRev));
            }
            else
            {
                m_Logger.LogError("Depot path {Path} reported repeatedly ({LbrPath}+{LbrRev})", depotSubPath, lbrFile, lbrRev);
            }
        }

        private HashSet<string> m_DepotPathsSeen = new();
        private List<LibrarianFileParseEntry> m_Files = new();

        public List<LibrarianFileParseEntry> Files => m_Files;
    }

    internal class WorkspacePathKeyResponseParser
    {
        public readonly PInvoke.HandleWorkspaceLibraryFileRecordCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private readonly ILogger m_Logger;

        public WorkspacePathKeyResponseParser(ILogger logger)
        {
            m_Logger = logger;

            _onBufferReadyInst = new PInvoke.HandleWorkspaceLibraryFileRecordCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

        void OnBufferReady(string depotSubPath, uint revision, string lbrFile, string lbrRev)
        {
            if (m_DepotPathsSeen.Add(depotSubPath))
            {
                m_Files.Add(new LibrarianWorkspaceFileParseEntry(depotSubPath, revision, lbrFile, lbrRev));
            }
            else
            {
                m_Logger.LogError("Depot path {Path} reported repeatedly ({LbrPath}+{LbrRev})", depotSubPath, lbrFile, lbrRev);
            }
        }

        private HashSet<string> m_DepotPathsSeen = new();
        private List<LibrarianWorkspaceFileParseEntry> m_Files = new();

        public List<LibrarianWorkspaceFileParseEntry> Files => m_Files;
    }

    public class LibrarianFileParseEntry: IDepotFileWithKey
    {
        public string DepotFile {get; init; }
        public string LbrPath { get; init; }
        public string LbrRev { get; init; }

        public LibrarianFileParseEntry(string depotFileSubPath, string lbrPath, string lbrRev)
        {
            DepotFile = depotFileSubPath;
            LbrPath = lbrPath;
            LbrRev = lbrRev;
        }

        internal FileKey ToFileKey()
        {
            return new FileKey(LbrPath, LbrRev);
        }
    }

    public class LibrarianWorkspaceFileParseEntry : LibrarianFileParseEntry, IWorkspaceFileWithKey
    {
        public uint Revision { get; init; }

        public LibrarianWorkspaceFileParseEntry(string depotFilePath, uint revision, string lbrPath, string lbrRev):
            base(depotFilePath, lbrPath, lbrRev)
        {
            Revision = revision;
        }

        internal WorkspaceFileKey ToWorkspaceFileKey()
        {
            return new WorkspaceFileKey(LbrPath, LbrRev, Revision);
        }
    }

    internal class GenericStdOutHelper
    {
        public readonly PInvoke.HandleStandardContentCallback _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        public List<string> m_WriteStream = new();
        public Dictionary<string, string> m_Props = new();

        public GenericStdOutHelper()
        {
            _onBufferReadyInst = new PInvoke.HandleStandardContentCallback(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);
        }

        void OnBufferReady(string content)
        {
            m_WriteStream.Add(content);

            if (content.Contains(' '))
            {
                m_Props[content.Substring(0, content.IndexOf(' '))] = content.Substring(content.IndexOf(" ") + 1);
            }
        }
    }
}
