using WW.VV.Core.Stores;

namespace WW.VV.Core
{
    public interface ILayerSerializationContext
    {
        void SerializeObject(ISerializableObject childNode);

        void AddContent(ILayerMergeContext layerMergeContext);
        void AddContent(ILayerLoadContext layerMergeContext);
        void LoadFrom(string name);
        Dictionary<FileBlockKey, FileBlockPlacement> GetFileBlockData();
        void Complete(string manifestDir);
        void AddBlock(ISerializableObject fileNode, FileBlockPlacement info_FrameStreamBlockOffset, CacheBlock block);
        void AddRemovedObject(RemovedObjectInfo childNode);
    }
}