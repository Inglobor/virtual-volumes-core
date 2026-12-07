using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Reflection.Metadata;

using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Core.Stores;
using WW.VV.Layers.Local.Storage;
using WW.VV.Common;

namespace WW.VV.Layers.Local
{
    internal class ChildNode : IDisposable, ISerializableObject, IDbgEnumInfoSource, INamedObject
    {
        protected readonly Layer m_Layer;

        internal Layer Layer => m_Layer;
        ISerializableLayer ISerializableObject.Layer => m_Layer;


        protected DirectoryNode? m_Parent;

        public DirectoryNode? Parent => m_Parent;

        public CanonicObjectName Name { get; protected set; }

        /// <summary>
        /// Currently pending handles.
        /// </summary>
        private List<HandleWrapper>? m_Handles;         //TODO: This could eventually be a linked list
        protected ulong m_ObjectID;
        public ulong ID => m_ObjectID;

        public virtual ulong EffectiveID => throw new NotImplementedException();

        protected readonly object m_DbgLock = new();

        internal uint Depth => ((m_Parent == null) ? m_Layer.Depth : (m_Parent.Depth + 1));
        public int HandleCount => (m_Handles?.Count ?? 0);

        /// <summary>
        /// If set the node represents deleted content.
        /// </summary>
        protected bool m_IsDeletedObject;

        protected SecurityAttributes m_SecurityAttributes = new();

        public ChildNode(Layer layer, DirectoryNode? parent, CanonicObjectName name)
        {
            Name = name;
            m_Layer = layer;
            m_Parent = parent;
        }

        protected bool HasDeletePending => MarkedForDeletionOnClose;
        public bool MarkedForDeletionOnClose { get; protected set; }

        /// <summary>
        /// If set the object was replaced by another object on the same path (by e.g. a move) and should not be a subject to regular "delete from tree on last handle released".
        /// </summary>
        public bool MarkedAsReplaced { get; protected set; }

        internal void MarkAsReplaced()
        {
            MarkedAsReplaced = true;
        }

        internal IVolumeObjectInfo? TryPreCreateHandle(IoRequestContext context, CanonicObjectName name, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult, uint depth)
        {
            HandleWrapper? newHandle = null;
            //SystemErrorCode errorCode = SystemErrorCode.Success;

#warning TODO: I should check for compat between attributes (RO) and access requested

            // TODO: I should unify usage of this - some paths call this ahead on their own
            bool registerForSerialization = false;

            Monitor.Enter(m_DbgLock);

            try
            {
                if (HasDeletePending)
                {
                    if (m_Handles.All(h => ((h.Flags & HandleFlags.CleanedUp) == HandleFlags.CleanedUp)) == false)
                    {
                        // There is one or more handle which is not cleaned up yet -> cannot allow handle creation
                        queryResult = new();
                        queryResult.IsDeleted = false;
                        queryResult.ParentFound = true;
                        queryResult.PathError = false;
                        queryResult.SystemErrorCode = SystemErrorCode.AccessDenied;

                        return null;
                    }
                    // else there may be handles/pending deletion state, but 
                }

                if ((options & VoAccessorOptions.NoAccessor) == VoAccessorOptions.NoAccessor)
                {
                    queryResult = new();
                    queryResult.IsDeleted = m_IsDeletedObject;
                    queryResult.ParentFound = true;
                    queryResult.PathError = false;
                    queryResult.ObjectFound = true;
                    queryResult.Succesfull = true;
                    queryResult.SystemErrorCode = SystemErrorCode.Success;

                    return null;
                }

                switch (disposition)
                {
                    case VoCreationDispositionX.OpenExisting:
                        if (m_IsDeletedObject || HasDeletePending)
                        {
                            // Not here and don't look below
                            queryResult = new()
                            {
                                IsDeleted = true,
                                ParentFound = true,
                                PathError = true
                            };

                            return null;
                        }

                        //if (ApiHelpers.IsWriteAccess(accessFlags))
                        //{
                        //    // Cannot open here, the layer is read only
                        //    queryResult = new VOIQueryResult();
                        //    queryResult.AccessUnsupportedOnLayer = true;
                        //    queryResult.ObjectFound = true;
                        //    queryResult.ObjectIsFile = (this is FileNode);

                        //    return null;
                        //}

                        break;

                    case VoCreationDispositionX.TruncateExisting:
                        {
                            if (m_IsDeletedObject || HasDeletePending)
                            {
                                // Not here and don't look below
                                queryResult = new()
                                {
                                    IsDeleted = true,
                                    ParentFound = true,
                                    PathError = true
                                };

                                return null;
                            }

                            SystemErrorCode attributeResult = GetAttributes(context, out FileAttributes attributes);

#warning TODO Interpret result

                            if ((attributes & FileAttributes.ReadOnly) != 0)
                            {
                                // Read only -> cannot allow the access
                                queryResult = new()
                                {
                                    IsDeleted = false,
                                    ParentFound = true,
                                    PathError = false,
                                    AccessUnsupportedOnLayer = true,
                                    SystemErrorCode = SystemErrorCode.AccessDenied
                                };

                                return null;
                            }

                            // File exists, I can go ahead and truncate as long as other handles allow that
                        }

                        break;

                    case VoCreationDispositionX.CreateAlways:
                        {
                            //if (m_IsDeletedObject)
                            //{
                            //    // Not here and don't look below
                            //    queryResult = new VOIQueryResult
                            //    {
                            //        IsDeleted = true,
                            //        ParentFound = true,
                            //        PathError = true
                            //    };

                            //    return null;
                            //}

                            if (m_IsDeletedObject == false)
                            {
                                SystemErrorCode attributeResult = GetAttributes(context, out FileAttributes attributes);

#warning TODO Interpret result

                                if ((attributes & FileAttributes.ReadOnly) != 0)
                                {
                                    // Read only -> cannot allow the access
                                    queryResult = new()
                                    {
                                        IsDeleted = false,
                                        ParentFound = true,
                                        PathError = false,
                                        AccessUnsupportedOnLayer = true,
                                        SystemErrorCode = SystemErrorCode.AccessDenied
                                    };

                                    return null;
                                }
                            }

                            // File exists, I can go ahead and re-create as long as other handles allow that
                        }

                        break;

                    default:
                        if (m_IsDeletedObject == false)
                        {
                            // Already here
                            queryResult = new VOIQueryResult
                            {
                                IsDeleted = false,
                                ParentFound = true,
                                PathError = false,
                                SystemErrorCode = SystemErrorCode.AlreadyExists,
                            };

                            return null;
                        }

                        // File does not exist (is deleted), I can go ahead and re-create as long as other handles allow that
                        break;
                }

                // Try grant the handle & result per existing handles
                if (m_Handles != null)
                {
                    // TODO: Devise "HasAnyFlag"
                    bool wantsRead = ((accessFlags & VoAccessFlags.AnyContentRead) != 0);
                    bool wantsWrite = ((accessFlags & VoAccessFlags.AnyContentWrite) != 0);
                    bool compatible = true;

                    foreach (var handle in m_Handles)
                    {
                        // Check incoming access is compatible with existing share
                        if (wantsRead && (handle.ShareModeAllowsRead == false))
                        {
                            Layer.Volume.Logger.LogTrace("Handle access is not compatible: wants read ({Access}) and share mode on existing handle does not allow reads ~ {Mode}", accessFlags, handle.ShareMode);

                            compatible = false;

                            break;
                        }

                        if (wantsWrite && (handle.ShareModeAllowsWrite == false))
                        {
                            Layer.Volume.Logger.LogTrace("Handle access is not compatible: wants write ({Access}) and share mode on existing handle does not allow writes ~ {Mode}", accessFlags, handle.ShareMode);

                            compatible = false;

                            break;
                        }

                        // Check incoming share is compatible with existing access
                        if (((shareMode & VoShareModeX.Read) != VoShareModeX.Read) && ((handle.AccessFlags & VoAccessFlags.AnyContentRead) != 0))
                        {
                            Layer.Volume.Logger.LogTrace("Handle access is not compatible: requests no-read share mode ({Mode}) and access on existing handle requires read ~ {Access}", shareMode, handle.AccessFlags);

                            compatible = false;

                            break;
                        }

                        if (((shareMode & VoShareModeX.Write) != VoShareModeX.Write) && ((handle.AccessFlags & VoAccessFlags.AnyContentWrite) != 0))
                        {
                            Layer.Volume.Logger.LogTrace("Handle access is not compatible: requests no-write share mode ({Mode}) and access on existing handle requires write ~ {Access}", shareMode, handle.AccessFlags);

                            compatible = false;

                            break;
                        }
                    }

                    if (compatible == false)
                    {
                        Layer.Volume.Logger.LogTrace("Handle access is not compatible: rejecting");

                        queryResult = new VOIQueryResult
                        {
                            ParentFound = true,
                            SystemErrorCode = SystemErrorCode.SharingViolation
                        };

                        return null;
                    }
                }
                else
                {
                    m_Handles = new List<HandleWrapper>();
                }

                bool reCreating = (m_IsDeletedObject || HasDeletePending);

                // No longer deleted
                m_IsDeletedObject = false;
                MarkedForDeletionOnClose = false;

                if (reCreating)
                {
                    registerForSerialization = true;

                    foreach (var handle in m_Handles)
                    {
                        handle.Flags |= HandleFlags.ForDeletedObject;
                    }

                    // If re-creating and name canonicalization is in effect, the effective name _may be different_ from current one
                    Name.UpdateOriginal(name.Original);
                }

                queryResult = new()
                {
                    Succesfull = true,
                    SystemErrorCode = ((reCreating == false) && (disposition == VoCreationDispositionX.CreateAlways)) ? SystemErrorCode.AlreadyExists : SystemErrorCode.Success
                };

                newHandle = m_Layer.GetSubContext(context).AcquireHandleWrapper();

                newHandle.AccessFlags = accessFlags;
                newHandle.ShareMode = shareMode;
                newHandle.Disposition = disposition;
                newHandle.Options = options;
                newHandle.m_Owner = this;
                newHandle.Pending = true;

                m_Handles.Add(newHandle);
            }
            finally
            {
                Monitor.Exit(m_DbgLock);
            }

            OnHandleCreated(context, newHandle, disposition);

            if (registerForSerialization)
            {
                RegisterForSerialization(context);
            }

            return newHandle;
        }

        protected virtual void OnHandleCreated(IoRequestContext context, HandleWrapper newHandle, VoCreationDispositionX disposition)
        {
        }

        internal void ReleaseHandle(IoRequestContext ioRequestContext, HandleWrapper handleWrapper)
        {
            Monitor.Enter(m_DbgLock);

            bool lastHandle;

            try
            {
                if ((m_Handles == null) || (m_Handles.Remove(handleWrapper) == false))
                {
                    Debug.Assert(false);

                    return;
                }

                lastHandle = (m_Handles.Count == 0);
            }
            finally
            {
                Monitor.Exit(m_DbgLock);
            }

            if (lastHandle)
            {
                OnLastHandleReleased(ioRequestContext);
            }

            var layerContext = m_Layer.GetSubContext(ioRequestContext);

            layerContext.ReleaseHandleWrapper(handleWrapper);
        }

        internal void OnHandleCleanedUp(IoRequestContext ioRequestContext, HandleWrapper handleWrapper)
        {
            // TODO: Setting the cleaned up flag should be done here with lock perhaps
            Monitor.Enter(m_DbgLock);

            bool lastHandle;

            try
            {
                if (m_Handles == null)
                {
                    Debug.Assert(false);

                    return;
                }

                lastHandle = m_Handles.All(h => (h.Flags & HandleFlags.CleanedUp) == HandleFlags.CleanedUp);
            }
            finally
            {
                Monitor.Exit(m_DbgLock);
            }

            if (lastHandle)
            {
                OnLastHandleCleanedUp(ioRequestContext);
            }
        }

        protected virtual void OnLastHandleCleanedUp(IoRequestContext ioRequestContext)
        {
        }

        protected virtual void OnLastHandleReleased(IoRequestContext ioRequestContext)
        {
        }

        internal SystemErrorCode GetAttributes(IoRequestContext context, ref VolumeObjectAllInformation attributes)
        {
            attributes.CreationTime = DateTime.UtcNow.ToInteropFileTime();
            attributes.LastAccessTime = DateTime.UtcNow.ToInteropFileTime();
            attributes.LastWriteTime = DateTime.UtcNow.ToInteropFileTime();

            FillAttributesInternal(context, ref attributes);

            return SystemErrorCode.Success;
        }
        internal virtual SystemErrorCode GetAttributes(IoRequestContext context, out FileAttributes attributes)
        {
#warning TODO Abstract
            throw new InvalidOperationException();
        }


#warning TODO: Different format?
        protected DateTime m_CreationTime;
        protected DateTime m_LastAccessTime;
        protected DateTime m_LastWriteTime;

        protected virtual void FillAttributesInternal(IoRequestContext context, ref VolumeObjectAllInformation attributes)
        {
            attributes.CreationTime = m_CreationTime.ToInteropFileTime();
            attributes.LastAccessTime = m_LastAccessTime.ToInteropFileTime();
            attributes.LastWriteTime = m_LastWriteTime.ToInteropFileTime();
            attributes.Id = m_ObjectID;

            attributes.SecurityAttributes = m_SecurityAttributes;
        }
        internal CanonicObjectPath? GetSessionPath()
        {
            CanonicObjectPathBuilder builder = new();

            builder.Append(m_Layer.Path);

            AppendToPath(null!, ref builder);

            return builder.ToCanonicObjectPath();
        }
        protected void AppendToPath(IoRequestContext context, ref CanonicObjectPathBuilder builder)
        {
            if (m_Parent != null)
            {
                m_Parent.AppendToPath(context, ref builder);
                builder.Append(context, Name);
            }
        }

        public bool IsDeleted => m_IsDeletedObject;

        internal virtual VolumeObjectEnumInfo GetEnumInfo(IoRequestContext context)
        {
            //return new VolumeObjectEnumInfo()
            //{
            //    Attributes = AttributesUnsafe,
            //    Size = 0,
            //    Name = Name.Original,
            //}

            throw new NotImplementedException();
        }

        internal virtual void CommitDeletion(IoRequestContext ioRequestContext)
        {
            Debug.Assert(m_Handles.Where(h => (h.Flags & HandleFlags.CleanedUp) != HandleFlags.CleanedUp).Count() == 0);
            m_IsDeletedObject = true;
        }

        internal virtual WriteLayerObjectDescriptor GetDbgDescriptor()
        {
            throw new InvalidOperationException();
        }

        internal void OnInstantiated()
        {
            lock (m_DbgLock)
            {
                Debug.Assert(HasDeletePending == false); // TODO: Maybe fail here? Try repro?

                m_IsDeletedObject = false;
            }
        }

        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: Report as failure but do not assert
                    //SDebug.Assert((m_Handles == null) || (m_Handles.Count == 0));

                    List<HandleWrapper>? handles = m_Handles;

                    m_Handles = null;

                    if (handles != null)
                    {
                        foreach (HandleWrapper handle in handles)
                        {
                            handle.Detach();
                            handle.Dispose();
                        }

                        handles.Clear();
                    }
                }

                disposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        internal virtual bool Flush(IoRequestContext ioRequestContext)
        {
            return true;
        }

        internal virtual void ReleaseInterLayerLinks(IoRequestContext ioRequestContext)
        {
        }

        private readonly object m_SerializationLock = new();
        private FrameContext? m_TargetFrame;

        enum SerializationOpType
        {
            None,
            Serialize,
            Remove
        }

        private SerializationOpType m_SerializationOpType;

        /// <summary>
        /// Registers the object for serialization within current storage frame as the object is about to get changed and the change shall be part of the frame.
        /// </summary>
        internal void RegisterForSerialization(IoRequestContext context)
        {
#warning More call sites
            Debug.Assert(context.SC != null);

            FrameContext? targetContext = null;

            lock (m_SerializationLock)
            {
                if (m_TargetFrame == null)
                {
                    m_TargetFrame = context.SC.FrameContext;
                    m_SerializationOpType = SerializationOpType.Serialize;
                }
                else if (object.ReferenceEquals(m_TargetFrame, context.SC.FrameContext))
                {
                    m_SerializationOpType = SerializationOpType.Serialize;
                }
                else
                {
                    // Serialization pending for older frame -> I need to wait for it to complete and _then_ mark.
                    targetContext = m_TargetFrame;
                }
            }

            if (targetContext == null)
            {
                m_TargetFrame.RegisterObjectChange(this);

                return;
            }

            targetContext.WaitForPendingIO();
            targetContext.ExpediteSerialization(this);

            // Now finally I can mark this object for serialization in current frame as well
            lock (m_SerializationLock)
            {
                m_TargetFrame = context.SC.FrameContext;
                m_SerializationOpType = SerializationOpType.Serialize;
            }

            m_TargetFrame.RegisterObjectChange(this);
        }
        /// <summary>
        /// Registers the object for removal in storage data.
        /// </summary>
        /// <remarks>
        /// This is intended to be one-way trip, outside world expects to never hear of this object again after the method completes.
        /// </remarks>
        internal void RegisterForRemoval(IoRequestContext context)
        {
#warning More call sites
            Debug.Assert(context.SC != null);

            FrameContext? targetContext = null;

            lock (m_SerializationLock)
            {
                if (m_TargetFrame == null)
                {
                    m_TargetFrame = context.SC.FrameContext;
                    m_SerializationOpType = SerializationOpType.Remove;
                }
                else if (object.ReferenceEquals(m_TargetFrame, context.SC.FrameContext))
                {
                    m_SerializationOpType = SerializationOpType.Remove;
                }
                else
                {
                    // Serialization pending for older frame -> I need to wait for it to complete and _then_ mark.
                    targetContext = m_TargetFrame;
                }
            }

            if (targetContext == null)
            {
                m_TargetFrame.RegisterObjectRemoval(this);

                return;
            }

            targetContext.WaitForPendingIO();
            targetContext.ExpediteSerialization(this);

            // Now finally I can mark this object for serialization in current frame as well
            lock (m_SerializationLock)
            {
                m_TargetFrame = context.SC.FrameContext;
                m_SerializationOpType = SerializationOpType.Remove;
            }

            m_TargetFrame.RegisterObjectRemoval(this);
        }

        public void NotifySerialized(FrameContext frameContext)
        {
            lock (m_SerializationLock)
            {
                Debug.Assert(frameContext == m_TargetFrame);

                m_TargetFrame = null;
                m_SerializationOpType = SerializationOpType.None;
            }
        }
        internal void DbgForceDeleted()
        {
#warning TODO: Lock object usage
            m_IsDeletedObject = true;
        }

        public string GetDescription()
        {
            return $"{Name} ({IsDeleted}, {HasDeletePending}, {m_Handles?.Count ?? 0}, {GetType().Name})";
        }

        internal void UnsafeRegisterHandles(List<HandleWrapper> handles)
        {
            Monitor.Enter(m_DbgLock);

            try
            {
                if ((m_Handles == null) || (m_Handles.Count == 0))
                {
                    return;
                }

                handles.AddRange(m_Handles);
            }
            finally
            {
                Monitor.Exit(m_DbgLock);
            }
        }

        #region Extended attributes
        protected Dictionary<ObjectName, EANode>? m_ExtendedAttributes = null;

        // #error TODO: Pull this up to higher-level API/to the handle!
        /// <summary>
        /// Gets local extended attribute entries.
        /// </summary>
        /// <remarks>
        /// NOTE: The implementation does not expect EAs on derivation sources at the moment.
        /// </remarks>
        internal void GetEaEntries(IoRequestContext ioRequestContext, Dictionary<ObjectName, ExtendedAttributeEnumInfo> infos)
        {
            if (m_ExtendedAttributes != null)
            {
                foreach (var child in m_ExtendedAttributes)
                {
                    if (infos.ContainsKey(child.Key))
                    {
                        // Enumerated from higher overlay tiers
                        continue;
                    }

                    // Add entry for said child
                    infos[child.Key] = child.Value.GetEnumInfo(ioRequestContext);
                }
            }
        }
        internal void GetEaEntryByName(IoRequestContext ioRequestContext, ObjectName name, out ExtendedAttributeEnumInfo? info)
        {
            info = null;

            if (m_ExtendedAttributes != null)
            {
                if (m_ExtendedAttributes.TryGetValue(name, out EANode? ea))
                {
                    info = ea.GetEnumInfo(ioRequestContext);
                }
            }
        }

        internal SystemErrorCode ReadEAValue(IoRequestContext ioRequestContext, ObjectName name, BufferAdapter content, out uint bytesWritten)
        {
            bytesWritten = 0;

            return SystemErrorCode.FileNotFound;
        }

        internal SystemErrorCode WriteEAValue(IoRequestContext ioRequestContext, ObjectName name, BufferAdapter content, uint bytesToWrite)
        {
            return SystemErrorCode.NotSupported;
        }

        internal SystemErrorCode CreateEA(IoRequestContext ioRequestContext, ObjectName name, BufferAdapter content, uint bytesToWrite)
        {
            return SystemErrorCode.NotSupported;
        }

        internal SystemErrorCode DeleteEA(IoRequestContext ioRequestContext, EANode node)
        {
            lock (m_DbgLock)
            {
                if ((m_ExtendedAttributes == null) || (m_ExtendedAttributes.TryGetValue(node.Name, out EANode? confirm) == false) || (object.ReferenceEquals(node, confirm) == false))
                {
                    return SystemErrorCode.FileNotFound;
                }

                m_ExtendedAttributes.Remove(node.Name);
            }

            RegisterForSerialization(ioRequestContext);

            // Not necessary, it's enough that "self" is marked for serialization
            // node.RegisterForRemoval(ioRequestContext);

            if (node.Flush(ioRequestContext) == false)
            {
                // `Flush` does not do IO for deleted objects and should not fail
                Layer.Volume.Logger.LogCritical("Failed to flush deleted EA object at {Path}+{Name}", GetSessionPath()?.ToPureString(), node.Name);
            }

            // node.Dispose();

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode GetExtendedAttributeNames(List<string> eaNames, IoRequestContext ioRequestContext)
        {
            // TODO: EA-specific lock?
            lock (m_DbgLock)
            {
                if (m_ExtendedAttributes != null)
                {
                    eaNames.AddRange(m_ExtendedAttributes.Keys.Select(k => k.Name));
                }
            }

            return SystemErrorCode.Success;
        }

        public SystemErrorCode GetExtendedAttributeAccessor(IoRequestContext ioRequestContext, ObjectName name, ExtendedAttributeAccessMode accessMode, bool existingOnly, out IExtendedAttributeAccessorMaterializer? materializer)
        {
            materializer = default;

            bool createdNew = false;
            SystemErrorCode result;

            // TODO: EA-specific lock?
            lock (m_DbgLock)
            {
                if (existingOnly)
                {
                    if (m_ExtendedAttributes == null)
                    {
                        return SystemErrorCode.FileNotFound;
                    }

                    if (m_ExtendedAttributes.TryGetValue(name, out var eaNode) == false)
                    {
                        return SystemErrorCode.FileNotFound;
                    }

                    return eaNode.GetAccessorMaterializer(ioRequestContext, accessMode, false, out materializer);
                }
                else
                {
                    if (m_ExtendedAttributes == null)
                    {
                        m_ExtendedAttributes = new();
                    }

                    if (m_ExtendedAttributes.TryGetValue(name, out var eaNode) == false)
                    {
                        eaNode = m_ExtendedAttributes[name] = new EANode(ioRequestContext, this, name);
                        createdNew = true;
                    }

                    result = eaNode.GetAccessorMaterializer(ioRequestContext, accessMode, createdNew, out materializer);
                }
            }

            if (createdNew)
            {
                // TODO: "This"? Or merely the EA itself?
                RegisterForSerialization(ioRequestContext);
            }

            return result;
        }

        protected void DeserializeEAs(IoRequestContext context, ExtendedAttributeDescriptor[]? extendedAttributeDescriptors)
        {
            if ((extendedAttributeDescriptors == null) || (extendedAttributeDescriptors.Length == 0))
            {
                return;
            }

            m_ExtendedAttributes = new(extendedAttributeDescriptors.Length);
            
            foreach (ExtendedAttributeDescriptor descriptor in extendedAttributeDescriptors)
            {
                ObjectName name = m_Layer.Volume.ObjectNameProvider.GetName(descriptor.Name);
                EANode node = new(context, this, name);

                node.InitializeFromDescriptor(context, descriptor);
                m_ExtendedAttributes[name] = node;
            }
        }
        #endregion

        public RemovedObjectInfo GetRemovalInfo()
        {
            return new(ID, Parent?.ID);
        }

        internal SystemErrorCode GetSecurityAttributes(IoRequestContext context, out SecurityAttributes attributes)
        {
#warning TODO: This should include check for inherited attributes
            attributes = m_SecurityAttributes;

            return SystemErrorCode.Success;
        }

        internal void UpdateName(IoRequestContext ioRequestContext, CanonicObjectName name)
        {
            Name.UpdateOriginal(name.Original);

            RegisterForSerialization(ioRequestContext);
        }
    }
}
