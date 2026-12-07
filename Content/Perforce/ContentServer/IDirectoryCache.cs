using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer.Standard;

namespace WW.VV.Content.Perforce.ContentServer
{
    public interface IDirectoryCache: IDisposable
    {
        bool TryEnumerateDirectory(IP4ObjectHandle handle, string path, uint revision, out IP4FileSystemObjectInfo[]? objectInfos);
        bool TryGetContentKey(ConnectionConfiguration connectionConfiguration, string depotPath, uint changelist, out ContentKey? key, out bool queryNode, out bool queryFileKey);
        bool TryGetFileLength(IP4ObjectHandle handle, out ulong fileLength, out bool queryNode, out bool queryFileSize);
        void UpdateContentKey(ConnectionConfiguration connectionConfiguration, string depotPath, uint effectiveChangelist, ContentKey fileKey);
        void UpdateDirectoryEnumerationInfo(IP4ObjectHandle handle, int actualChangelist, List<FileNodeEntry>? files, List<DirNodeEntry>? dirs, string? explicitPath = null);
        bool UpdateFileLength(IContentServerRequestContext context, IP4ObjectHandle handle, ulong fileLength, int actualChangelist);
    }
}