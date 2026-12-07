using WW.VV.Content.Perforce.Common;

namespace WW.VV.Content.Perforce.ContentServer
{
    public interface ILowLevelContentServer : IDisposable
    {
        // Get file length
        bool GetFileLength(IContentServerRequestContext context, IP4ObjectHandle handle, out ulong fileLength, ulong fileSizeEstimate);

        // Get file content block
        bool GetFileContent(IContentServerRequestContext context, IP4ObjectHandle handle, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength, ulong fileSizeEstimate);

        // Provide streaming hint
        void HintContentAccess(IContentServerRequestContext context, ConnectionConfiguration connectionConfiguration, string depotPath, uint revision);

        void OnBackgroundTasksTick();
        void TryDeserialize();
        void Serialize();
    }
}
