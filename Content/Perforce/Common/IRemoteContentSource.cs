using WW.VV.Content.Perforce.Common;

namespace WW.VV.Content.Perforce.ContentServer
{
    public interface IRemoteContentSource: IDisposable
    {
        /// <summary>
        /// Full server + port address of the server the content source represents. This includes potential protocol and other relevant parts (e.g. `ssl:myperforce:1666`.
        /// </summary>
        string ServerAndPort { get; }

        ContentSourceCapabilities Capabilities { get; }

        bool EnumerateDirectory(DepotObjectHandle typedHandle, string? explicitPath, out IP4FileSystemObjectInfo[] objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs, out int actualChangelist);
        bool EnumerateDirectory(WorkspaceDirectoryHandle typedHandle, out IP4FileSystemObjectInfo[] objectInfos, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs);
        ContentKey? GetKey(string depotPath, uint revision, uint changelist);
    }
}