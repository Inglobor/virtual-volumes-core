namespace WW.VV.Content.Perforce.ContentServer.Standard
{
    /// <summary>
    /// Represents a node in the store graph.
    /// </summary>
    public class CompositeNode : NodeBase
    {
        /// <summary>
        /// Sub-nodes, if any.
        /// </summary>
        public Dictionary<string, CompositeNode>? SubNodes { get; set; }

        /// <summary>
        /// Set of node versions, if any.
        /// </summary>
        public List<NodeVersionRecordBase>? Versions { get; set; }
    }

    /// <summary>
    /// Represents arbitrary history record for the node valid between given two changelist numbers.
    /// </summary>
    /// <remarks>
    /// Note that From/To values do _not_ represent actual change points - the version node _may_ actually be valid before/after given cl # as well.
    /// </remarks>
    public abstract class NodeVersionRecordBase
    {
        /// <summary>
        /// First changelist number this version record is known to pertain to.
        /// </summary>
        public uint FromChangelist { get; set; }

        /// <summary>
        /// Last changelist number this version record is known to pertain to.
        /// </summary>
        public uint ToChangelist { get; set; }

        public abstract NodeType Type { get; }
    }

    /// <summary>
    /// Represents changelist range where the node was a file of certain specific fixed content - single specific version. It is not guaranteed that at "To" + 1 the file was different.
    /// </summary>
    public class FileVersionRecord : NodeVersionRecordBase
    {
        public override NodeType Type => NodeType.File;

        public uint Changelist { get; set; }
        public uint Version { get; set; }
        public FileAction Action { get; set; }
        public ulong? Size { get; set; }
    }

    public enum NodeType
    {
        File,
        Directory
    }

    /// <summary>
    /// Represents changelist range when this directory was induced by file(s) and/or sub-directories.
    /// </summary>
    public class DirectoryVersionRecord : NodeVersionRecordBase
    {
        public override NodeType Type => NodeType.Directory;
    }


}
