using WW.VV.Common;

namespace WW.VV.Core
{
    public interface ISerializableLayer
    {
        string Name { get; }

        DynamicContentDescriptor DbgGetDescriptor();
        ILayerSerializationContext CreateSerializationContext();
        ILayerMergeContext CreateStorageMergeContext();
        ILayerLoadContext CreateStorageLoadContext();

    }
}