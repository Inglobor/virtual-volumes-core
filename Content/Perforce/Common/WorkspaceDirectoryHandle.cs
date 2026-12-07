using WW.VV.Content.Perforce.Common;


namespace WW.VV.Content.Perforce.ContentServer
{
    /// <summary>
    /// Handle for directory within a workspace.
    /// </summary>
    public class WorkspaceDirectoryHandle : IP4ObjectHandle
    {
        public ConnectionConfiguration ConnectionConfiguration { get; init; }
        public string WorkspaceName { get; init; }

        /// <summary>
        /// Path of the directory within the workspace.
        /// </summary>
        public string WorkspacePath { get; init; }

        public string Path => $"//{WorkspaceName}/{WorkspacePath}";
    }
}
