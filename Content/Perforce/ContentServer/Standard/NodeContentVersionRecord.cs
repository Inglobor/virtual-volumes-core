using Perforce.P4;

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer.Standard.Model.Storage.V1;

namespace WW.VV.Content.Perforce.ContentServer.Standard
{
    /// <summary>
    /// Represents a file revision.
    /// </summary>
    public class FileObjectVersionRecord
    {
        public FileObjectVersionRecord(FileNodeEntry file)
        {
            // var name = Path.GetFileName(file.DepotPath);
            var name = file.DepotPath[(file.DepotPath.LastIndexOf('/') + 1)..];

            System.Diagnostics.Debug.Assert(name != null);

            Name = name;
            DepotPath = file.DepotPath;

            // TODO: Casts!
            Revision = (uint)file.FileRevision;
            Changelist = (uint)file.Changelist;

            FileSize = (file.TypeFlags == FileTypeFlags.Binary) ? file.FileSize : null;
            TypeFlags = file.TypeFlags;

            DateTime fileTime = DateTimeOffset.FromUnixTimeSeconds((long)file.FileChangeTime).UtcDateTime;
            DateTime clTime = DateTimeOffset.FromUnixTimeSeconds((long)file.ChangelistTime).UtcDateTime;

            // File time (last change time) as stored in P4 is older than changelist time
            LastWriteTime = fileTime;
            ChangelistTime = clTime;

            // TODO: Use other fields as well/keep track of size semantics?
        }

        private FileObjectVersionRecord()
        {
        }

        /// <summary>
        /// P4 revision of this file.
        /// </summary>
        public uint Revision { get; set; }

        /// <summary>
        /// Changelist which introduced this current file revision.
        /// </summary>
        public uint Changelist { get; set; }

        public ulong? FileSize { get; set; }

        public FileTypeFlags TypeFlags { get; set; }

        public string Name { get; set; }
        public string DepotPath { get; set; }

        public DateTime LastWriteTime { get; set; }

        // TODO: I should probably alter semantics of this somehow - this time should more or less represent a "time of rev #1" or such, it should not "change between versions" necessarilly (then again it can, per FS functionality).
        public DateTime ChangelistTime { get; set; }

        public string? KeyPath { get; set; }
        public string? KeyVersion { get; set; }


        public FileObjectVersionRecordStorageDescriptor ToStorageDescriptor()
        {
            return new FileObjectVersionRecordStorageDescriptor()
            {
                Name = Name,
                Revision = Revision,
                Changelist = Changelist,
                FileSize = FileSize,
                LastWriteTime = LastWriteTime,
                ChangelistTime = ChangelistTime,
                TypeFlags = TypeFlags,
                DepotPath = DepotPath,
                KeyPath = KeyPath,
                KeyVersion = KeyVersion
            };
        }

        internal static FileObjectVersionRecord FromDescriptor(FileObjectVersionRecordStorageDescriptor fileDescriptor)
        {
            FileObjectVersionRecord instance = new()
            {
                Name = fileDescriptor.Name,
                Revision = fileDescriptor.Revision,
                Changelist = fileDescriptor.Changelist,
                FileSize = fileDescriptor.FileSize,
                LastWriteTime = fileDescriptor.LastWriteTime,
                ChangelistTime = fileDescriptor.ChangelistTime,
                TypeFlags = fileDescriptor.TypeFlags,
                DepotPath = fileDescriptor.DepotPath,
                KeyPath = fileDescriptor.KeyPath,
                KeyVersion = fileDescriptor.KeyVersion
            };

            return instance;
        }
    }

    public class DirectoryObjectVersionRecord
    {
        public DirectoryObjectVersionRecord(DirNodeEntry dir)
        {
            var name = dir.Name;

            System.Diagnostics.Debug.Assert(name != null);

            Name = name;
        }

        private DirectoryObjectVersionRecord()
        {
        }

        public string Name { get; set; }

        public DirectoryObjectVersionRecordStorageDescriptor ToStorageDescriptor()
        {
            return new DirectoryObjectVersionRecordStorageDescriptor()
            {
                Name = Name
            };
        }

        internal static DirectoryObjectVersionRecord FromDescriptor(DirectoryObjectVersionRecordStorageDescriptor dirDescriptor)
        {
            return new DirectoryObjectVersionRecord()
            {
                Name = dirDescriptor.Name,
            };
        }
    }

    /// <summary>
    /// Represents history record for the node content valid between given two changelist numbers.
    /// </summary>
    /// <remarks>
    /// TODO review: Note that From/To values do _not_ represent actual change points - the version node _may_ actually be valid before/after given cl # as well.
    /// </remarks>
    public class NodeContentVersionRecord
    {
        public NodeContentVersionRecord(uint canonicRevision, uint lastKnownRevision, List<DirNodeEntry>? dirs, List<FileNodeEntry>? files)
        {
            CanonicChangelist = canonicRevision;
            LastKnownChangelist = lastKnownRevision;

            if (canonicRevision > lastKnownRevision)
            {
                throw new InvalidOperationException();
            }

            if (dirs != null)
            {
                Directories.AddRange(dirs.Select(dir => new DirectoryObjectVersionRecord(dir)));
            }

            if (files != null)
            {
                Files.AddRange(files.Where(f => f.Change != ChangeType.Delete).Select(file => new FileObjectVersionRecord(file)));
            }
        }

        private NodeContentVersionRecord()
        {
        }

        public List<FileObjectVersionRecord> Files { get; private set; } = new List<FileObjectVersionRecord>();
        public List<DirectoryObjectVersionRecord> Directories { get; private set; } = new List<DirectoryObjectVersionRecord>();

        /// <summary>
        /// Changelist this version record is valid from.
        /// </summary>
        public uint CanonicChangelist { get; set; }

        /// <summary>
        /// Last known changelist this version record is valid at.
        /// </summary>
        public uint LastKnownChangelist { get; set; }

        internal bool IsValidFor(uint revision)
        {
            return ((revision >= CanonicChangelist) && (revision <= LastKnownChangelist));
        }

        internal bool HasDirectory(string name)
        {
            foreach (var directory in Directories)
            {
                if (string.Equals(directory.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal bool IsContentMatch(List<FileNodeEntry>? files, List<DirNodeEntry>? dirs)
        {
            if ((Files.Count != (files?.Count ?? 0)) || (Directories.Count != (dirs?.Count ?? 0)))
            {
                return false;
            }

            if (dirs != null)
            {
                var lookup = Directories.ToLookup(d => d.Name);

                foreach (var dir in dirs)
                {
                    string name = dir.Name;

                    if (lookup.Contains(name) == false)
                    {
                        return false;
                    }
                }
            }

            if (files != null)
            {
                var lookup = Files.ToDictionary(f => f.Name);

                foreach (var file in files)
                {
                    int slash = file.DepotPath!.LastIndexOf('/');
                    string name = file.DepotPath.Substring(slash + 1);

                    if (lookup.TryGetValue(name, out FileObjectVersionRecord? fileRecord) == false)
                    {
                        return false;
                    }

                    if ((file.FileRevision != fileRecord.Revision)
                        || (file.Changelist != fileRecord.Changelist))
                    {
                        return false;
                    }

                    // File size can mismatch for a number of reasons, only expect match if this is binary file
                    if ((file.TypeFlags == FileTypeFlags.Binary) && (file.FileSize != fileRecord.FileSize.GetValueOrDefault()))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        internal FileSizeQueryResult TryGetFileSize(string fileName, out ulong fileLength, out ulong fileRevision)
        {
            fileRevision = 0;

            var fileEntry = Files.FirstOrDefault(file => file.Name == fileName);

            if (fileEntry == null)
            {
                fileLength = 0;

                return FileSizeQueryResult.NoSuchFile;
            }

            fileRevision = fileEntry.Revision;

            if (fileEntry.FileSize.HasValue == false)
            {
                fileLength = 0;

                return FileSizeQueryResult.SizeUnknown;
            }

            fileLength = fileEntry.FileSize.Value;

            return FileSizeQueryResult.Success;
        }

        internal FileKeyQueryResult TryGetFileKey(string fileName, out ContentKey? key)
        {
            key = null;

            var fileEntry = Files.FirstOrDefault(file => file.Name == fileName);

            if (fileEntry == null)
            {
                return FileKeyQueryResult.NoSuchFile;
            }

            if ((fileEntry.KeyPath == null) || (fileEntry.KeyVersion == null))
            {
                return FileKeyQueryResult.KeyUnknown;
            }

            key = new() { Path = fileEntry.KeyPath, Rev = fileEntry.KeyVersion };

            return FileKeyQueryResult.Success;
        }

        internal NodeContentVersionRecordStorageDescriptor ToStorageDescriptor()
        {
            NodeContentVersionRecordStorageDescriptor descriptor = new NodeContentVersionRecordStorageDescriptor();

            descriptor.CanonicChangelist = this.CanonicChangelist;
            descriptor.LastKnownChangelist = this.LastKnownChangelist;
            descriptor.Files = this.Files.Select(file => file.ToStorageDescriptor()).ToList();
            descriptor.Directories = this.Directories.Select(directory => directory.ToStorageDescriptor()).ToList();

            return descriptor;
        }

        internal static NodeContentVersionRecord FromDescriptor(NodeContentVersionRecordStorageDescriptor descriptor)
        {
            NodeContentVersionRecord instance = new();

            instance.CanonicChangelist = descriptor.CanonicChangelist;
            instance.LastKnownChangelist = descriptor.LastKnownChangelist;
            instance.Files = descriptor.Files.Select(fileDescriptor => FileObjectVersionRecord.FromDescriptor(fileDescriptor)).ToList();
            instance.Directories = descriptor.Directories.Select(dirDescriptor => DirectoryObjectVersionRecord.FromDescriptor(dirDescriptor)).ToList();

            return instance;
        }
    }

    internal enum FileKeyQueryResult
    {
        /// <summary>
        /// There's no file with given name in the version information.
        /// </summary>
        NoSuchFile,

        KeyUnknown,
        Success
    }

    internal enum FileSizeQueryResult
    {
        /// <summary>
        /// There's no file with given name in the version information.
        /// </summary>
        NoSuchFile,

        SizeUnknown,
        Success
    }

    internal enum NodeQueryResult
    {
        /// <summary>
        /// The directory sought after in fact does not exist at given revision (either directory itself or its ancestor).
        /// </summary>
        ContentDoesNotExistAtRevision,

        /// <summary>
        /// Content node for given path was found.
        /// NOTE: this says nothing about actual content as of given revision.
        /// </summary>
        NodeFound,

        /// <summary>
        /// Content node for given path was not found, just an ancestor node.
        /// NOTE: this says nothing about actual content as of given revision.
        /// </summary>
        AncestorNodeFound,
    }

    public class ContentNode
    {
        public string Name { get; set; }

        public List<NodeContentVersionRecord> Versions { get; private set; } = new();

        public Dictionary<string, ContentNode> ChildNodes { get; private set; } = new();

        /// <summary>
        /// Provides deepest node at given path, or null if target is determined to not exist at given revision.
        /// </summary>
        /// <returns>Deepest content node found for given path, or null if information available indicates the target content does not exist as of given revision.</returns>
        internal ContentNode? GetDeepestNodeByPath(Span<string> path, uint revision, out uint nodeDepth, out uint effectiveChangelist)
        {
            nodeDepth = 0;

            var res = GetDeepestNodeByPathInternal(path, revision, ref nodeDepth, out ContentNode? node, out effectiveChangelist);

            if (res == NodeQueryResult.ContentDoesNotExistAtRevision)
            {
                // Desired node does not exist at revision requested
                return null;
            }

            // Search found a node. It may or may not be the target node, depending on value of `nodeDepth` returned. Search also determined the initial `revision` being queried is equivalent to `effectiveRevision`.
            // TODO: yielding `effectiveRevision` might be pointless...?
            // - querying any source using either of those should yield the same final outcome
            // - sources may contain info for canonic/older revs than the 'high' one
            // - I might do the version info query here instead?

            return node;
        }

        internal bool TryGetVersion(uint effectiveRevision, [NotNullWhen(true)] out NodeContentVersionRecord? version)
        {
            foreach (var version1 in Versions)
            {
                if ((version1.CanonicChangelist <= effectiveRevision) && (version1.LastKnownChangelist >= effectiveRevision))
                {
                    version = version1;

                    return true;
                }
            }

            version = null;

            return false;
        }

        /// <summary>
        /// Updates information contained within node's sub-tree with information on node defined by path fragment for given revision range.
        /// </summary>
        /// <param name="path">Node path within the depot.</param>
        /// <param name="startSegment">First path segment to consider (preceding segments match path of current node).</param>
        /// <param name="contentRevision">Revision since when the content being provided applies (= changelist which introduced current state).</param>
        /// <param name="lastKnownRevision">Last known revision at which the content being provided applies (= no changes in node between `contentRevision` and this one).</param>
        /// <param name="files">File states for given revision.</param>
        /// <param name="dirs">Dir states for given revision.</param>
        internal void Update(string[] path, uint startSegment, uint contentRevision, uint lastKnownRevision, List<FileNodeEntry>? files, List<DirNodeEntry>? dirs)
        {
            if (startSegment == path.Length)
            {
                // Do the update here!
                // There should not be any record covering the range <contentRevision, lastKnownRevision>, if there is one 'complain' and replace it with this one. Else create new one.

                // Assuming versions are unordered at the moment
                bool matched = false;

                for (int index = 0; index < Versions.Count;)
                {
                    var entry = Versions[index];

                    if ((entry.CanonicChangelist > lastKnownRevision) || (entry.LastKnownChangelist < contentRevision))
                    {
                        // No range match
                        ++index;

                        continue;
                    }

                    if ((entry.CanonicChangelist != contentRevision) || (entry.IsContentMatch(files, dirs) == false))
                    {
                        // Spurious match
                        Versions.RemoveAt(index);

                        continue;
                    }

                    // Extensible match
                    entry.LastKnownChangelist = Math.Max(entry.LastKnownChangelist, lastKnownRevision);
                    matched = true;

                    // I should still go through the rest of entries and remove spurious ones.
                    ++index;
                }

                if (matched)
                {
                    return;
                }

                // No match => insert
                Versions.Add(new NodeContentVersionRecord(contentRevision, lastKnownRevision, dirs, files));

                return;
            }

            // Not the node in question, descend
            string nextPathSegment = path[startSegment];
            ContentNode child = null;

            lock (ChildNodes)
            {
                if (ChildNodes.TryGetValue(nextPathSegment, out child) == false)
                {
                    ChildNodes[nextPathSegment] = child = new ContentNode() { Name = nextPathSegment };
                }
            }

            child.Update(path, startSegment + 1, contentRevision, lastKnownRevision, files, dirs);
        }

        internal void UpdateFileSize(string[] segments, int startSegment, uint effectiveRevision, ulong localSize)
        {
            if (startSegment + 1 == segments.Length)
            {
                // Do the update here!
                NodeContentVersionRecord? version = Versions.FirstOrDefault(v => (v.CanonicChangelist <= effectiveRevision) && (v.LastKnownChangelist >= effectiveRevision));

                if (version != null)
                {
                    var fileEntry = version.Files.FirstOrDefault(file => file.Name == segments.Last());

                    if (fileEntry != null)
                    {
                        fileEntry.FileSize = localSize;
                    }
                }

                return;
            }

            // Not the node in question, descend
            string nextPathSegment = segments[startSegment];
            ContentNode child = null;

            lock (ChildNodes)
            {
                if (ChildNodes.TryGetValue(nextPathSegment, out child) == false)
                {
                    ChildNodes[nextPathSegment] = child = new ContentNode() { Name = nextPathSegment };
                }
            }

            child.UpdateFileSize(segments, startSegment + 1, effectiveRevision, localSize);
        }

        private NodeQueryResult GetDeepestNodeByPathInternal(Span<string> path, uint changelist, ref uint nodeDepth, out ContentNode? node, out uint effectiveChangelist)
        {
            if (path.IsEmpty)
            {
                // I'm querying this node, and found it -> good.
                // TODO: Probably return 'more' ~ the actual version info?

                node = this;
                effectiveChangelist = changelist;

                return NodeQueryResult.NodeFound;
            }

            // Look at the version information available at this node. If the version I'm after exists here I can use it to:
            // a) check whether the sub-node I'm after exists at said revision
            // b) optimize query revision since the version information also includes the revision this version info changed at

            string nextPathSegment = path[0];
            var versionInfo = GetVersionRecord(changelist);

            effectiveChangelist = changelist;

            if (versionInfo != null)
            {
                // Version info exists and this means several things:
                // - Node may disprove existence of target node at this revision
                // - Provide me with more specific revision to ask downstream

                // TODO: Sub-optimal, I repeat the lookup later?
                if (versionInfo.HasDirectory(nextPathSegment) == false)
                {
                    // Current child node does not exist at this revision
                    node = null;

                    return NodeQueryResult.ContentDoesNotExistAtRevision;
                }

                // Directory does exist at given revision -> adjust effective revision if possible
                System.Diagnostics.Debug.Assert(effectiveChangelist >= versionInfo.CanonicChangelist);

                effectiveChangelist = versionInfo.CanonicChangelist;
            }

            ContentNode child = null;
            bool found;

            lock (ChildNodes)
            {
                found = ChildNodes.TryGetValue(nextPathSegment, out child);
            }

            if (found)
            {
                nodeDepth += 1;

                return child.GetDeepestNodeByPathInternal(path.Slice(1), effectiveChangelist, ref nodeDepth, out node, out effectiveChangelist);
            }

            // I don't have _any_ information on the sub-node -> I should just ask for it
            node = this;

            return NodeQueryResult.AncestorNodeFound;
        }

        private NodeContentVersionRecord? GetVersionRecord(uint changelist)
        {
            foreach (var version in Versions)
            {
                if (version.IsValidFor(changelist))
                {
                    return version;
                }
            }

            return null;
        }

        public ContentNodeStorageDescriptor ToStorageDescriptor()
        {
            ContentNodeStorageDescriptor descriptor = new();

            descriptor.Name = this.Name;
            descriptor.ChildNodes = this.ChildNodes.Values.Select(node => node.ToStorageDescriptor()).ToList();
            descriptor.Versions = this.Versions.Select(version => version.ToStorageDescriptor()).ToList();

            return descriptor;
        }

        internal static ContentNode FromDescriptor(ContentNodeStorageDescriptor? descriptor)
        {
            if (descriptor == null)
            {
                return new ContentNode();
            }

            ContentNode node = new();

            node.Name = descriptor.Name;
            node.ChildNodes = descriptor.ChildNodes.Select(childNodeDescriptor => ContentNode.FromDescriptor(childNodeDescriptor)).ToDictionary(node => node.Name);
            node.Versions = descriptor.Versions.Select(versionDescriptor => NodeContentVersionRecord.FromDescriptor(versionDescriptor)).ToList();

            return node;


            throw new NotImplementedException();
        }

        internal void UpdateFileKey(string[] segments, int startSegment, uint effectiveRevision, string lbrPath, string lbrRevision)
        {
            if (startSegment + 1 == segments.Length)
            {
                // Do the update here!
                NodeContentVersionRecord? version = Versions.FirstOrDefault(v => (v.CanonicChangelist <= effectiveRevision) && (v.LastKnownChangelist >= effectiveRevision));

                if (version != null)
                {
                    var fileEntry = version.Files.FirstOrDefault(file => file.Name == segments.Last());

                    if (fileEntry != null)
                    {
                        fileEntry.KeyPath = lbrPath;
                        fileEntry.KeyVersion = lbrRevision;
                    }
                }

                return;
            }

            // Not the node in question, descend
            string nextPathSegment = segments[startSegment];
            ContentNode child = null;

            lock (ChildNodes)
            {
                if (ChildNodes.TryGetValue(nextPathSegment, out child) == false)
                {
                    ChildNodes[nextPathSegment] = child = new ContentNode() { Name = nextPathSegment };
                }
            }

            child.UpdateFileKey(segments, startSegment + 1, effectiveRevision, lbrPath, lbrRevision);
        }
    }

    //public abstract class NodeVersionRecordBase
    //{
    //    /// <summary>
    //    /// First changelist number this version record is known to pertain to.
    //    /// </summary>
    //    public uint FromChangelist { get; set; }

    //    /// <summary>
    //    /// Last changelist number this version record is known to pertain to.
    //    /// </summary>
    //    public uint ToChangelist { get; set; }

    //    public abstract NodeType Type { get; }
    //}

}
