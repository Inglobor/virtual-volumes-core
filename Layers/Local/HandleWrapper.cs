using Microsoft.Extensions.Logging;
using System.Diagnostics;

using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.Local
{
    class HandleWrapper : IVolumeObjectAccessor, IVolumeObjectInfo, IDisposable
    {
        // Original requested attributes
        public VoAccessFlags AccessFlags { get; set; }
        public VoShareModeX ShareMode { get; set; }
        public VoCreationDispositionX Disposition { get; set; }
        public VoAccessorOptions Options { get; set; }

        public ulong ObjectID => m_Owner.EffectiveID;

        public ChildNode m_Owner;
        private string? m_DbgWhoStack;
        private int m_DbgWhoID;

        public INamedObject Object => m_Owner;

        /// <summary>
        /// If set, the handle has been detached from its owner forcibly.
        /// </summary>
        private bool m_Detached = false;

        // TODO: Should this one use lock?
        public bool Detached => m_Detached;

        /// <summary>
        /// TODO: Clarify the purpose, it _should_ be just about pending init state.?
        /// </summary>
        public bool Pending { get; set; }
        public bool ShareModeAllowsRead => ((ShareMode & VoShareModeX.Read) == VoShareModeX.Read);
        public bool ShareModeAllowsWrite => ((ShareMode & VoShareModeX.Write) == VoShareModeX.Write);

        private bool m_UpdateAccessTime = true;
        private bool m_UpdateWriteTime = true;

        public HandleFlags Flags { get; set; } = HandleFlags.None;

        private object GetLock()
        {
            return this;
        }

        public void HandleCleanup(IIoRequestContext context)
        {
            var volume = m_Owner.Layer.Volume;
            IoRequestContext ioRequestContext = volume.GetContext(context, out ContextFlags flags);

            try
            {
                // TODO Use interlocked or such maybe?
                lock (GetLock())
                {
                    Flags |= HandleFlags.CleanedUp;

                    // Do not update times following the cleanup, such IO is no longer user-driven and updates are undesirable.
                    m_UpdateAccessTime = false;
                    m_UpdateWriteTime = false;
                }

                m_Owner.OnHandleCleanedUp(ioRequestContext, this);
            }
            finally
            {
                volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        public void Release(IIoRequestContext? context = null)
        {
            if (Detached)
            {
                return;
            }

            var dbgWho = m_Owner;

            var volume = m_Owner.Layer.Volume;
            IoRequestContext ioRequestContext = volume.GetContext(context, out ContextFlags flags);

            try
            {
                bool isCleanedUp;

                lock (GetLock())
                {
                    isCleanedUp = ((Flags & HandleFlags.CleanedUp) == HandleFlags.CleanedUp);
                    Flags |= HandleFlags.CleanedUp;
                }

                if (isCleanedUp == false)
                {
                    m_Owner.OnHandleCleanedUp(ioRequestContext, this);
                }

                if (Detached == false)
                {
                    // TODO: I should make sure this object can never be reused concurrently on another thread ~ id est that cached handles are context-specific
                    m_Owner.ReleaseHandle(ioRequestContext, this);
                }
            }
            catch (NullReferenceException)
            {
                dbgWho.Layer.Volume.Logger.LogError("NRE when releasing handle: {Path}: {ClearLocation} ({Id}, {ThisID}) {Here}", dbgWho.GetSessionPath(), this.m_DbgWhoStack, this.m_DbgWhoID, Environment.CurrentManagedThreadId, Environment.StackTrace);

                throw;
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
                return ReadIntern(ioRequestContext, fileOffset, ref buffer, length, out bytesRead);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode ReadIntern(IoRequestContext ioRequestContext, ulong fileOffset, ref BufferAdapter buffer, uint length, out uint bytesRead)
        {
            bytesRead = 0;

            if (((AccessFlags & VoAccessFlags.ReadData) != VoAccessFlags.ReadData) && ((AccessFlags & VoAccessFlags.GenericRead) != VoAccessFlags.GenericRead))
            {
                return SystemErrorCode.AccessDenied;
            }

            if (m_Owner is FileNode fileNode)
            {
                return fileNode.Read(ioRequestContext, fileOffset, ref buffer, length, m_UpdateAccessTime, out bytesRead);
            }
            else
            {
                return SystemErrorCode.InvalidFunction;
            }
        }

        public SystemErrorCode Write(bool append, bool constrained, ulong fileOffset, ref BufferAdapter buffer, uint length, out uint bytesWritten, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return WriteIntern(ioRequestContext, append, constrained, fileOffset, ref buffer, length, out bytesWritten);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode WriteIntern(IoRequestContext ioRequestContext, bool append, bool constrained, ulong fileOffset, ref BufferAdapter buffer, uint length, out uint bytesWritten)
        {
            bytesWritten = 0;

            if ((AccessFlags & VoAccessFlags.AnyContentWrite) == 0)
            {
                if (ioRequestContext.OverrideWriteAccessCheck == false)
                {
                    return SystemErrorCode.AccessDenied;
                }
            }

            if (m_Owner is FileNode fileNode)
            {
                return fileNode.Write(ioRequestContext, append, constrained, fileOffset, ref buffer, length, m_UpdateAccessTime, m_UpdateWriteTime, out bytesWritten);
            }
            else
            {
                return SystemErrorCode.InvalidFunction;
            }
        }

        public SystemErrorCode GetAttributes(ref VolumeObjectAllInformation attributes, IIoRequestContext? context = null)
        {
            // TODO Should these use lock?
            if (Detached)
            {
                return SystemErrorCode.InvalidHandle;
            }

            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return m_Owner.GetAttributes(ioRequestContext, ref attributes);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
        public SystemErrorCode GetAttributes(IIoRequestContext context, out FileAttributes attributes)
        {
            return m_Owner.GetAttributes((IoRequestContext) context, out attributes);
        }
        public SystemErrorCode GetSecurityAttributes(IIoRequestContext context, out SecurityAttributes attributes)
        {
            return m_Owner.GetSecurityAttributes((IoRequestContext) context, out attributes);
        }

        public SystemErrorCode SetAttributes(IIoRequestContext context, FileAttributes attributes, SecurityAttributes? securityAttributes)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return SetAttributesIntern(ioRequestContext, attributes, securityAttributes);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode SetAttributesIntern(IoRequestContext ioRequest, FileAttributes attributes, SecurityAttributes? securityAttributes)
        {
            if (m_Owner is FileNode file)
            {
                return file.SetAttributes(ioRequest, attributes, securityAttributes);
            }
            else if (m_Owner is DirectoryNode dir)
            {
                return dir.SetAttributes(ioRequest, attributes, securityAttributes);
            }

            return SystemErrorCode.InvalidFunction;
        }

        public bool IsDirectory => (m_Owner is DirectoryNode);
        public VoAccessFlags GrantedAccess => AccessFlags;
        public CanonicObjectName Name => m_Owner.Name;
        public CanonicObjectPath Path => m_Owner.GetSessionPath();

        public CanonicObjectPath GetPath(IIoRequestContext context)
        {
            return Path;
        }

        public ILayerBase Layer => m_Owner.Layer;

        public SystemErrorCode SetEndOfFile(ulong offset, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return SetEndOfFileIntern(ioRequestContext, offset);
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
                return SetAllocationSizeIntern((IoRequestContext) context, offset);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode SetEndOfFileIntern(IoRequestContext ioRequest, ulong offset)
        {
            if (m_Owner is FileNode file)
            {
                return file.SetEndOfFile(ioRequest, offset);
            }

            return SystemErrorCode.InvalidFunction;
        }

        private SystemErrorCode SetAllocationSizeIntern(IoRequestContext ioRequest, ulong offset)
        {
            if (m_Owner is FileNode file)
            {
                return file.SetAllocationSize(ioRequest, offset);
            }

            return SystemErrorCode.InvalidFunction;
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
            // TODO: This one can have content from other layers at the same space, starting with "this" layer

            // Get all layers, go through them in order, starting with current layer
            var layers = this.m_Owner.Layer.Volume.GetLayers();

            Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos = ioRequestContext.EnumInfos;

            for (uint index = m_Owner.Layer.Order; index < layers.Count; ++index)
            {
                var layer = layers[(int)index];

                layer.GetEntriesByPath(ioRequestContext, m_Owner.GetSessionPath(), infos, out bool terminalNode);

                if (terminalNode)
                {
                    break;
                }
            }

            // TODO: I'll probably need to add entries for current directory and for the parent, if present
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
            // HACK: Just using full search

            // Get all layers, go through them in order, starting with current layer
            var layers = this.m_Owner.Layer.Volume.GetLayers();

            Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos = ioRequestContext.EnumInfos;

            for (uint index = m_Owner.Layer.Order; index < layers.Count; ++index)
            {
                var layer = layers[(int)index];

                layer.GetEntriesByPath(ioRequestContext, m_Owner.GetSessionPath(), infos, out bool terminalNode);

                if (terminalNode)
                {
                    break;
                }
            }

            if (infos.TryGetValue(canonicObjectName, out entryInfo) && (entryInfo.IsDeleted == false))
            {
                Debug.Assert(entryInfo.CreationTime != DateTime.MinValue);

                return SystemErrorCode.Success;
            }

            return SystemErrorCode.FileNotFound;
        }

        public SystemErrorCode Move(CanonicObjectPath targetPath, bool replaceIfExists, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return MoveIntern(ioRequestContext, targetPath, replaceIfExists);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode MoveIntern(IoRequestContext ioRequestContext, CanonicObjectPath targetPath, bool replaceIfExists)
        {
            if ((AccessFlags & VoAccessFlags.AnyContentWrite) == 0)
            {
                return SystemErrorCode.AccessDenied;
            }

            if (m_Owner is FileNode fileNode)
            {
                return fileNode.Move(ioRequestContext, this, targetPath, replaceIfExists);
            }
            else
            {
                return (m_Owner as DirectoryNode)!.Move(ioRequestContext, this, targetPath);
            }
        }

        public SystemErrorCode SetDeleteFileInformation(bool setDeleteFlag, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return SetDeleteFileInformationIntern(ioRequestContext, setDeleteFlag);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode SetDeleteFileInformationIntern(IoRequestContext ioRequestContext, bool setDeleteFlag)
        {
            if ((AccessFlags & VoAccessFlags.Delete) == 0)
            {
                return SystemErrorCode.AccessDenied;
            }

            if (m_Owner is FileNode fileNode)
            {
                return fileNode.SetDeleteFileInformation(ioRequestContext, setDeleteFlag);
            }
            else if (m_Owner is DirectoryNode dirNode)
            {
                return dirNode.SetDeleteFileInformation(ioRequestContext, setDeleteFlag);
            }
            else
            {
                // TODO: Trace issue
                Debug.Assert(false);

                return SystemErrorCode.InvalidFunction;
            }
        }

        public SystemErrorCode SetTimes(DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime, IIoRequestContext? context = null)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return SetTimesIntern(ioRequestContext, creationTime, lastAccessTime, lastWriteTime);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }

        private SystemErrorCode SetTimesIntern(IoRequestContext context, DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime)
        {
            m_UpdateWriteTime = (lastWriteTime != DateTime.MaxValue);
            m_UpdateAccessTime = (lastAccessTime != DateTime.MaxValue);

            DateTime effectiveAccessTime = lastAccessTime == DateTime.MaxValue ? DateTime.MinValue : lastAccessTime;
            DateTime effectiveWriteTime = lastWriteTime == DateTime.MaxValue ? DateTime.MinValue : lastWriteTime;

            if (m_Owner is FileNode file)
            {
                return file.SetTimes(context, creationTime, effectiveAccessTime, effectiveWriteTime);
            }
            else if (m_Owner is DirectoryNode dir)
            {
                return dir.SetTimes(context, creationTime, effectiveAccessTime, effectiveWriteTime);
            }

            //return SystemErrorCode.InvalidFunction;

            throw new NotImplementedException();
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
            if (m_Owner is FileNode file)
            {
                return file.GetTimes(context, out creationTime, out lastAccessTime, out lastWriteTime);
            }
            else if (m_Owner is DirectoryNode dir)
            {
                return dir.GetTimes(context, out creationTime, out lastAccessTime, out lastWriteTime);
            }

            //return SystemErrorCode.InvalidFunction;

            throw new NotImplementedException();
        }

        internal void Clear()
        {
            this.m_DbgWhoStack = Environment.StackTrace;
            this.m_DbgWhoID = Environment.CurrentManagedThreadId;

            this.AccessFlags = default;
            this.Disposition = default;
            this.Flags = default;
            this.Options = default;
            this.Pending = false;
            this.ShareMode = default;
            this.m_Owner = null!;
            this.m_UpdateAccessTime = true;
            this.m_UpdateWriteTime = true;
        }

        internal void Detach()
        {
            lock (GetLock())
            {
                m_Detached = true;
            }
        }

        public void Dispose()
        {
            Clear();
        }

        public SystemErrorCode GetExtendedAttributeNames(List<string> eaNames, IIoRequestContext ioRequestContext)
        {
            return m_Owner.GetExtendedAttributeNames(eaNames, (IoRequestContext) ioRequestContext);
        }
        public SystemErrorCode GetExtendedAttributeAccessor(IIoRequestContext context, ObjectName name, ExtendedAttributeAccessMode accessMode, bool existingOnly, out IExtendedAttributeAccessorMaterializer? materializer)
        {
            IoRequestContext ioRequestContext = m_Owner.Layer.Volume.GetContext(context, out ContextFlags flags);

            try
            {
                return m_Owner.GetExtendedAttributeAccessor(ioRequestContext, name, accessMode, existingOnly, out materializer);
            }
            finally
            {
                m_Owner.Layer.Volume.ReleaseContext(ioRequestContext, flags);
            }
        }
    }
}
