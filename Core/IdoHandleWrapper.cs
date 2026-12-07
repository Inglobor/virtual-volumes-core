using WW.VV.Core.APIs;

namespace WW.VV.Core
{
    partial class IdoHandleWrapper : IVolumeObjectInfo
    {
        // Original requested attributes
        public VoAccessFlags AccessFlags { get; init; }
        public VoShareModeX ShareMode { get; init; }
        public VoCreationDispositionX Disposition { get; init; }
        public VoAccessorOptions Options { get; init; }

        private readonly InfrastructureDirectoryObject m_Owner;

        //private bool m_Pending;

        public IdoHandleWrapper(InfrastructureDirectoryObject owner, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options)
        {
            m_Owner = owner;

            AccessFlags = accessFlags;
            ShareMode = shareMode;
            Disposition = disposition;
            Options = options;

            //m_Pending = true;
        }

        public bool ShareModeAllowsRead => ((ShareMode & VoShareModeX.Read) == VoShareModeX.Read);

        IVolumeObjectAccessor IVolumeObjectInfo.GetCompatibleAccessor(IoRequestContext context)
        {
            //m_Pending = false;

            return this;
        }
    }
}