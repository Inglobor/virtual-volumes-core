using WW.VV.Core.APIs;

namespace WW.VV.Core
{
    /// <summary>
    /// Represents non-handle accessor to a volume object (id est file or directory).
    /// </summary>
    // TODO: Internal, not public?
    public interface IVolumeObjectInfo
    {
        public IVolumeObjectAccessor GetCompatibleAccessor(IoRequestContext context);
    }
}