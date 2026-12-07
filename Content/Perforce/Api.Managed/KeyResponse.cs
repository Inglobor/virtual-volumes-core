using WW.VV.Common.Configuration;

namespace WW.VV.Content.Perforce.Api.Managed
{
    public class KeyResponse
    {
        public string LbrPath { get; set; }
        public string LbrRevision { get; set; }
    }

    public class KeysRequest
    {
        public string? DepotPath { get; set; }
        public string? WorkspaceName { get; set; }
        public ulong Revision { get; set; }

        public bool IsRecursive { get; set; }
        public bool IsPlainPath { get; set; }
        public bool IsWorkspace { get; set; }
    }

    public class WorkspaceInformationRequest
    {
        public string? WorkspaceName { get; set; }
    }

    public class FileKeyInfo : KeyResponse
    {
        /// <summary>
        /// Depot path of a file key information pertains to.
        /// </summary>
        /// <remarks>
        /// The path can be relative depending on usage scenario.
        /// </remarks>
        public string DepotPath { get; set; }
    }

    public class KeysResponse
    {
        public FileKeyInfo[] Files { get; set; }
    }
    
    public class WorkspaceFileKeyInfo : FileKeyInfo
    {
        public uint Revision { get; set; }
    }

    public class WorkspaceKeysResponse
    {
        public WorkspaceFileKeyInfo[] Files { get; set; }
    }
}
