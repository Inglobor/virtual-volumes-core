
using Microsoft.Extensions.Logging;

using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.PerforceMirror
{
    sealed class HandleWrapper : IVolumeObjectAccessor, IVolumeObjectInfo, IDisposable
    {
        // Original requested attributes
        public VoAccessFlags AccessFlags { get; set; }
        public VoShareModeX ShareMode { get; set; }
        public VoCreationDispositionX Disposition { get; set; }
        public VoAccessorOptions Options { get; set; }

#warning TODO: Visibility
        public ChildNode? m_Owner;

        public INamedObject Object => m_Owner;

#warning TODO validity?
        public ulong ObjectID => m_Owner?.ObjectID ?? 0;

        public bool Pending { get; set; }
        public bool ShareModeAllowsRead => ((ShareMode & VoShareModeX.Read) == VoShareModeX.Read);
        public void HandleCleanup(IIoRequestContext ioRequestContext)
        {
        }

        public void Release(IIoRequestContext? context = null)
        {
            var volume = m_Owner.Layer.Volume;

            IoRequestContext ioRequestContext = volume.EnsureTerminalContext(context, out ContextFlags flags);

            try
            {
                m_Owner.ReleaseHandle(ioRequestContext, this);
            }
            finally
            {
                volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        IVolumeObjectAccessor IVolumeObjectInfo.GetCompatibleAccessor(IoRequestContext context)
        {
            Pending = false;

            return this;
        }

        public SystemErrorCode Read(ulong fileOffset, ref BufferAdapter buffer, uint length, out uint bytesRead, IIoRequestContext? context = null)
        {
            m_Owner.Layer.Volume.IoStats.OnReadOp();

            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return Read(ioRequestContext, fileOffset, ref buffer, length, out bytesRead);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        public SystemErrorCode Read(IIoRequestContext ioRequestContext, ulong fileOffset, ref BufferAdapter buffer, uint length, out uint bytesRead)
        {
            if (m_Owner is FileNode fileNode)
            {
                // TODO: Cast - needs to be checked or needs to accept the interface etc.
                return fileNode.Read(ioRequestContext as IoRequestContext, fileOffset, ref buffer, length, out bytesRead);
            }
            else
            {
                bytesRead = 0;

                return SystemErrorCode.InvalidFunction;
            }
        }

        public SystemErrorCode Write(bool append, bool constrained, ulong m_FileOffset, ref BufferAdapter buffer, uint length, out uint bytesWritten, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return WriteIntern(out bytesWritten);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private static SystemErrorCode WriteIntern(out uint bytesWritten)
        {
            bytesWritten = 0;

            return SystemErrorCode.InvalidFunction;
        }

        public SystemErrorCode GetAttributes(ref VolumeObjectAllInformation attributes, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return GetAttributes(ioRequestContext, ref attributes);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
        public SystemErrorCode GetAttributes(IIoRequestContext context, out FileAttributes attributes)
        {
            return m_Owner.GetAttributes(context, out attributes);
        }

        public SystemErrorCode GetAttributes(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            return m_Owner.GetAttributes(ioRequestContext, ref attributes);
        }
        public SystemErrorCode GetSecurityAttributes(IIoRequestContext context, out SecurityAttributes attributes)
        {
            return m_Owner.GetSecurityAttributes(context, out attributes);
        }

        public SystemErrorCode SetAttributes(IIoRequestContext context, FileAttributes attributes, SecurityAttributes? securityAttributes)
        {
            return SystemErrorCode.AccessDenied;
        }

        public bool IsDirectory => (m_Owner is DirectoryNode);
        public VoAccessFlags GrantedAccess => AccessFlags;
        public CanonicObjectName Name => m_Owner.Name;
        public CanonicObjectPath Path => m_Owner.GetSessionPath();

        public ILayerBase Layer => m_Owner.Layer;

        public SystemErrorCode SetEndOfFile(ulong offset, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return SetEndOfFileIntern();
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
        public SystemErrorCode SetAllocationSize(ulong offset, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return SetAllocationSizeIntern();
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode SetEndOfFileIntern()
        {
            if (m_Owner is FileNode)
            {
                return SystemErrorCode.AccessDenied;
            }

            return SystemErrorCode.InvalidFunction;
        }
        private SystemErrorCode SetAllocationSizeIntern()
        {
            if (m_Owner is FileNode)
            {
                return SystemErrorCode.AccessDenied;
            }

            return SystemErrorCode.InvalidFunction;
        }

        public CanonicObjectPath GetPath(IIoRequestContext context)
        {
            // TODO Not sure whether this can yield null path when a handle is valid - for root object of the layer perhaps?
            return m_Owner.GetSessionPath(context);
        }
        public SystemErrorCode GetDirectoryEntries(List<VolumeObjectEnumInfo> entryInfos, IIoRequestContext? context = null)
        {
            m_Owner.Layer.Volume.IoStats.OnAllEntriesEnumOp();

            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return GetDirectoryEntriesIntern(ioRequestContext, entryInfos);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
        private SystemErrorCode GetDirectoryEntriesIntern(IoRequestContext ioRequestContext, List<VolumeObjectEnumInfo> entryInfos)
        {
            // Get all layers, go through them in order
            var layers = this.m_Owner.Layer.Volume.GetLayers();

            Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos = ioRequestContext.EnumInfos;

            for (uint index = 0; index < layers.Count; ++index)
            {
                var layer = layers[(int)index];

                layer.GetEntriesByPath(ioRequestContext, m_Owner.GetSessionPath(ioRequestContext), infos, out bool terminalNode);

                if (terminalNode)
                {
                    break;
                }
            }

            entryInfos.AddRange(infos.Values.Where(e => e.IsDeleted == false));

            return SystemErrorCode.Success;
        }
        public SystemErrorCode GetDirectoryEntry(CanonicObjectName canonicObjectName, out VolumeObjectEnumInfo entryInfo, IIoRequestContext? context = null)
        {
            m_Owner.Layer.Volume.IoStats.OnSingleEntryEnumOp();

            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return GetDirectoryEntryIntern(ioRequestContext, canonicObjectName, out entryInfo);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
        private SystemErrorCode GetDirectoryEntryIntern(IoRequestContext ioRequestContext, CanonicObjectName canonicObjectName, out VolumeObjectEnumInfo entryInfo)
        {
#warning HACK: Just using full search

            // Get all layers, go through them in order, starting with current layer
            var layers = this.m_Owner.Layer.Volume.GetLayers();

            Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos = ioRequestContext.EnumInfos;

            for (uint index = m_Owner.Layer.Order; index < layers.Count; ++index)
            {
                var layer = layers[(int)index];

                IoRequestResult result = layer.GetEntriesByPath(ioRequestContext, m_Owner.GetSessionPath(ioRequestContext), infos, out bool terminalNode);

                if (result.IsFailure)
                {
                    // TODO: Proper error code? Get it from `result`?
                    entryInfo = default;

                    return SystemErrorCode.InvalidParameter;
                }

                if (terminalNode)
                {
                    break;
                }
            }

            if (infos.TryGetValue(canonicObjectName, out entryInfo) && (entryInfo.IsDeleted == false))
            {
                return SystemErrorCode.Success;
            }

            return SystemErrorCode.FileNotFound;
        }

        public SystemErrorCode Move(CanonicObjectPath canonicObjectPath, bool replaceIfExists, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return SystemErrorCode.NotSupported;
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
        public SystemErrorCode SetDeleteFileInformation(bool setDeleteFlag, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return SystemErrorCode.AccessDenied;
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
        public SystemErrorCode SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, IIoRequestContext? context = null)
        {
            m_Owner.Layer.Volume.Logger.LogError("Attempting to set times on read-only implementation - this should never happen. Target FSO: {Path}", Path.ToString());

            return SystemErrorCode.AccessDenied;
        }
        public SystemErrorCode GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return GetTimesIntern(ioRequestContext, out creationTime, out lastAccessTime, out lastWriteTime);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode GetTimesIntern(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            if (m_Owner is FileNode fileNode)
            {
                return fileNode.GetTimes(context, out creationTime, out lastAccessTime, out lastWriteTime);
            }
            else if (m_Owner is DirectoryNode directory)
            {
                return directory.GetTimes(context, out creationTime, out lastAccessTime, out lastWriteTime);
            }

            creationTime = DateTime.MinValue;
            lastAccessTime = DateTime.MinValue;
            lastWriteTime = DateTime.MinValue;

            return SystemErrorCode.InvalidFunction;
        }

        internal void Clear()
        {
            this.m_Owner = null;
            this.Pending = false;
        }

        public void Dispose()
        {
            Clear();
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
