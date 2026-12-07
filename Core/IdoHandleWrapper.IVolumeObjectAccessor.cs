using System.Diagnostics;

using WW.VV.Common.Paths;
using WW.VV.Core.APIs;

namespace WW.VV.Core
{
    partial class IdoHandleWrapper : IVolumeObjectAccessor
    {
        public bool IsDirectory => true;
        public VoAccessFlags GrantedAccess => AccessFlags;
        public CanonicObjectName Name => m_Owner.Name;
        public CanonicObjectPath Path => m_Owner.GetSessionPath(null);
        
        public CanonicObjectPath GetPath(IIoRequestContext context)
        {
            return Path;
        }

        public ulong ObjectID => m_Owner.ObjectID;
        public INamedObject Object => m_Owner;

        public ILayerBase Layer => null!;

        public SystemErrorCode Read(ulong fileOffset, ref BufferAdapter buffer, uint length, out uint bytesRead, IIoRequestContext? context = null)
        {
            bytesRead = 0;

            return SystemErrorCode.InvalidFunction;
        }
        public SystemErrorCode Read(IoRequestContext ioRequestContext, ulong fileOffset, ref BufferAdapter buffer, uint length, out uint bytesRead)
        {
            // TODO? Clean prev call up?
            bytesRead = 0;

            return SystemErrorCode.InvalidFunction;
        }

        public SystemErrorCode Write(bool append, bool constrained, ulong m_FileOffset, ref BufferAdapter buffer, uint length, out uint bytesWritten, IIoRequestContext? context = null)
        {
            bytesWritten = 0;

            return SystemErrorCode.InvalidFunction;
        }
        public SystemErrorCode GetAttributes(ref VolumeObjectAllInformation attributes, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return GetAttributes(ioRequestContext, ref attributes);
            }
            finally
            {
                m_Owner.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        public SystemErrorCode GetAttributes(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            return m_Owner.GetAttributes(ioRequestContext, ref attributes);
        }
        public SystemErrorCode GetAttributes(IIoRequestContext ioRequestContext, out FileAttributes attributes)
        {
            return m_Owner.GetAttributes(ioRequestContext, out attributes);
        }
        public SystemErrorCode GetSecurityAttributes(IIoRequestContext context, out SecurityAttributes attributes)
        {
            attributes = new();

            return SystemErrorCode.Success;
        }

        public void HandleCleanup(IIoRequestContext ioRequestContext)
        {
        }

#warning The context should not be optional
        public void Release(IIoRequestContext? context = null)
        {
            m_Owner.ReleaseHandle(this);
        }
        public SystemErrorCode SetAttributes(IIoRequestContext context, FileAttributes fileAttributes, SecurityAttributes? securityAttributes)
        {
            return SystemErrorCode.AccessDenied;
        }
        public SystemErrorCode SetEndOfFile(ulong offset, IIoRequestContext? context = null)
        {
            return SystemErrorCode.AccessDenied;
        }
        public SystemErrorCode SetAllocationSize(ulong offset, IIoRequestContext? context = null)
        {
            return SystemErrorCode.AccessDenied;
        }

        public SystemErrorCode GetDirectoryEntries(List<VolumeObjectEnumInfo> entryInfos, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return GetDirectoryEntriesIntern(ioRequestContext, entryInfos);
            }
            finally
            {
                m_Owner.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode GetDirectoryEntriesIntern(IoRequestContext ioRequestContext, List<VolumeObjectEnumInfo> entryInfos)
        {
            var layers = this.m_Owner.Layers;
            Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos = ioRequestContext.EnumInfos;

            // TODO: Maybe this all should be done on IDO and not on handle?
            // TODO: Should I be adding .. and . here?
            // TODO: error code?
            m_Owner.GetChildIDOs(ioRequestContext, infos);

            for (uint index = 0; index < layers.Count; ++index)
            {
                var layer = layers[(int)index];

                if (layer.SinkDepth >= 0)
                {
                    layer.Layer.GetEntriesByPath(ioRequestContext, m_Owner.GetSessionPath(ioRequestContext), infos, out bool terminalNode);

                    if (terminalNode)
                    {
                        break;
                    }
                }
            }

            entryInfos.AddRange(infos.Values.Where(e => e.IsDeleted == false));

            return SystemErrorCode.Success;
        }
        public SystemErrorCode GetDirectoryEntry(CanonicObjectName canonicObjectName, out VolumeObjectEnumInfo entryInfo, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return GetDirectoryEntryIntern(ioRequestContext, canonicObjectName, out entryInfo);
            }
            finally
            {
                m_Owner.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode GetDirectoryEntryIntern(IoRequestContext ioRequestContext, CanonicObjectName canonicObjectName, out VolumeObjectEnumInfo entryInfo)
        {
            // HACK: Just using full search
            var layers = this.m_Owner.Layers;

            Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos = ioRequestContext.EnumInfos;

            // TODO: Maybe this all should be done on IDO and not on handle?
            // TODO: Should I be adding .. and . here?
            // TODO: error code?
            m_Owner.GetChildIDOs(ioRequestContext, infos);

            for (uint index = 0; index < layers.Count; ++index)
            {
                var layer = layers[(int)index];

                if (layer.SinkDepth >= 0)
                {
                    layer.Layer.GetEntriesByPath(ioRequestContext, m_Owner.GetSessionPath(ioRequestContext), infos, out bool terminalNode);

                    if (terminalNode)
                    {
                        break;
                    }
                }
            }

            if (infos.TryGetValue(canonicObjectName, out entryInfo) && (entryInfo.IsDeleted == false))
            {
                Debug.Assert(entryInfo.CreationTime != DateTime.MinValue);

                return SystemErrorCode.Success;
            }

            return SystemErrorCode.FileNotFound;
        }

        public SystemErrorCode Move(CanonicObjectPath canonicObjectPath, bool replaceIfExists, IIoRequestContext? context = null)
        {
            return SystemErrorCode.NotSupported;
        }
        public SystemErrorCode SetDeleteFileInformation(bool setDeleteFlag, IIoRequestContext? context = null)
        {
            return SystemErrorCode.NotSupported;
        }

        public SystemErrorCode SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, IIoRequestContext? context = null)
        {
            throw new NotSupportedException();
        }
        public SystemErrorCode GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return m_Owner.GetTimes(ioRequestContext, out creationTime, out lastAccessTime, out lastWriteTime);
            }
            finally
            {
                m_Owner.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        public SystemErrorCode GetExtendedAttributeNames(List<string> eaNames, IIoRequestContext ioRequestContext)
        {
            return SystemErrorCode.Success;
        }

        public SystemErrorCode GetExtendedAttributeAccessor(IIoRequestContext ioRequestContext, ObjectName name, ExtendedAttributeAccessMode accessMode, bool existingOnly, out IExtendedAttributeAccessorMaterializer? materializer)
        {
            materializer = default;

            return SystemErrorCode.FileNotFound;
        }
    }
}