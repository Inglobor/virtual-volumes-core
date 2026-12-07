using WW.VV.Core.Stores;

namespace WW.VV.Core
{
    public interface ISerializableObject
    {
        ISerializableLayer Layer { get; }

        /// <summary>
        /// Unique identifier of the object within the layer.
        /// </summary>
        ulong ID { get; }

        void NotifySerialized(FrameContext frame);
        RemovedObjectInfo GetRemovalInfo();
    }
}