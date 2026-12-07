using Microsoft.Extensions.Logging;

namespace WW.VV.Core
{
    public interface ILayerMergeContext
    {
        bool HasName { get; }

        void AddBaseContent(string folderPath);
        void ResolveManifest(ILogger logger, string manifestRootPath, List<ulong> obsoleteFileIDs);
        void BindName(string name);
    }
}