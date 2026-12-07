
using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Layers.PerforceMirror;
using WW.VV.Common;


namespace WW.VV.Layers.Perforce.Workspace
{
    internal class ChildNode: IDisposable, INamedObject
    {
        protected Layer m_Layer;

        public Layer Layer => m_Layer;
        public CanonicObjectName Name { get; protected set; }
        
        protected DirectoryNode? m_Parent;

        private List<HandleWrapper>? m_Handles;

        private object GetDbgLock()
        {
            return this;
        }

        private readonly uint m_ObjectID;
        private readonly bool m_HasLocalObjectID;

        internal ulong ObjectID
        {
            get
            {
                if (m_HasLocalObjectID)
                {
                    return m_ObjectID | m_Layer.ObjectID | Layer.LocalIdTag;
                }
                else
                {
                    return m_ObjectID | m_Layer.ObjectID;
                }
            }
        }

        /// <summary>
        /// If set the node represents deleted content.
        /// </summary>
        protected bool m_IsDeletedObject;
        private bool disposedValue;

        public ChildNode(Layer layer, DirectoryNode? parent, CanonicObjectName name, uint? id)
        {
            m_Layer = layer;
            m_Parent = parent;

            Name = name;

            m_HasLocalObjectID = (id.HasValue == false);
            m_ObjectID = id.HasValue ? id.Value : m_Layer.GetNextLocalObjectID();
        }

        internal IVolumeObjectInfo? TryPreCreateHandle(IoRequestContext context, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult, uint depth)
        {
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
                    if (m_IsDeletedObject)
                    {
                        // Not here and don't look below
                        queryResult = new VOIQueryResult
                        {
                            IsDeleted = true,
                            ParentFound = true,
                            PathError = true
                        };

                        return null;
                    }

                    if (ApiHelpers.IsWriteAccess(accessFlags))
                    {
                        // Cannot open here, the layer is read only
                        queryResult = new VOIQueryResult
                        {
                            AccessUnsupportedOnLayer = true,
                            ObjectFound = true,
                            ObjectIsFile = (this is FileNode),
                            Depth = depth
                        };

                        return null;
                    }

                    break;

                case VoCreationDispositionX.TruncateExisting:
                    if (m_IsDeletedObject)
                    {
                        // Not here and don't look below
                        queryResult = new VOIQueryResult
                        {
                            IsDeleted = true,
                            ParentFound = true,
                            PathError = true
                        };

                        return null;
                    }

                    // Cannot open here, the layer is read only
                    queryResult = new VOIQueryResult
                    {
                        ObjectFound = true,
                        ObjectIsFile = (this is FileNode),
                        AccessUnsupportedOnLayer = true,
                        SystemErrorCode = SystemErrorCode.AccessDenied,
                        Depth = depth
                    };

                    return null;

                case VoCreationDispositionX.CreateAlways:
                    if (m_IsDeletedObject)
                    {
                        // Not here and don't look below
                        queryResult = new VOIQueryResult
                        {
                            IsDeleted = true,
                            ParentFound = true,
                            PathError = true
                        };

                        return null;
                    }

                    // Cannot open here, the layer is read only
                    queryResult = new VOIQueryResult
                    {
                        AccessUnsupportedOnLayer = true,
                        ObjectFound = true,
                        ObjectIsFile = (this is FileNode),
                        SystemErrorCode = SystemErrorCode.AccessDenied,
                        Depth = depth
                    };

                    return null;

                case VoCreationDispositionX.CreateNew:
                    if (m_IsDeletedObject)
                    {
                        // Not here and don't look below
                        queryResult = new VOIQueryResult
                        {
                            IsDeleted = true,
                            ParentFound = true,
                            PathError = true
                        };

                        return null;
                    }

                    // Cannot create, the file exists + the layer does not support creation here
                    queryResult = new VOIQueryResult
                    {
                        AccessUnsupportedOnLayer = true,
                        ObjectFound = true,
                        ObjectIsFile = (this is FileNode),
                        SystemErrorCode = SystemErrorCode.FileExists,
                        Depth = depth
                    };

                    return null;

                default:
                    throw new NotImplementedException();
            }

            return CreateHandleIfCompatible(context, accessFlags, shareMode, disposition, options, out queryResult);
        }

        private IVolumeObjectInfo? CreateHandleIfCompatible(IoRequestContext context, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult)
        {

            // Try grant the handle & result per existing handles
            HandleWrapper newHandle = null;

            if (Monitor.TryEnter(GetDbgLock()) == false)
            {
                //Debugger.Break();

                //Debug.Assert(false, "Unexpected concurrency");
                Monitor.Enter(GetDbgLock());
            }

            try
            {
                if (m_Handles != null)
                {
                    // TODO: Devise "HasAnyFlag"
                    bool wantsRead = ((accessFlags & VoAccessFlags.AnyContentRead) != 0);
                    bool compatible = true;

                    foreach (var handle in m_Handles)
                    {
                        // Check incoming access is compatible with existing share
                        if (wantsRead && (handle.ShareModeAllowsRead == false))
                        {
                            compatible = false;

                            break;
                        }

                        // Check incoming share is compatible with existing access
                        if (((shareMode & VoShareModeX.Read) != VoShareModeX.Read)
                            && ((handle.AccessFlags & VoAccessFlags.AnyContentRead) != 0))
                        {
                            compatible = false;

                            break;
                        }
                    }

                    if (compatible == false)
                    {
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

                queryResult = new VOIQueryResult
                {
                    Succesfull = true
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
                Monitor.Exit(GetDbgLock());
            }

            return newHandle;
        }

        internal void ReleaseHandle(IoRequestContext ioRequestContext, HandleWrapper handleWrapper)
        {
            if (Monitor.TryEnter(GetDbgLock()) == false)
            {
                Monitor.Enter(GetDbgLock());
            }

            try
            {
                m_Handles.Remove(handleWrapper);
            }
            finally
            {
                Monitor.Exit(GetDbgLock());
            }

            var layerContext = m_Layer.GetSubContext(ioRequestContext);

            layerContext.ReleaseHandleWrapper(handleWrapper);
        }

        internal bool HasHandlesPending()
        {
            if (Monitor.TryEnter(GetDbgLock()) == false)
            {
                Monitor.Enter(GetDbgLock());
            }

            try
            {
                return (m_Handles != null) && (m_Handles.Count > 0);
            }
            finally
            {
                Monitor.Exit(GetDbgLock());
            }
        }

        internal SystemErrorCode GetAttributes(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            attributes.CreationTime = DateTime.UtcNow.ToInteropFileTime();
            attributes.LastAccessTime = DateTime.UtcNow.ToInteropFileTime();
            attributes.LastWriteTime = DateTime.UtcNow.ToInteropFileTime();

            FillAttributesInternal(ioRequestContext, ref attributes);

            return SystemErrorCode.Success;
        }
        internal virtual SystemErrorCode GetAttributes(IIoRequestContext context, out FileAttributes attributes)
        {
#warning TODO Abstract
            throw new InvalidOperationException();
        }

        protected virtual void FillAttributesInternal(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
        }

        internal CanonicObjectPath? GetSessionPath(IoRequestContext ioRequestContext = null)
        {
            CanonicObjectPathBuilder builder = new();

            builder.Append(m_Layer.Path);

            // TODO!!!
            AppendToPath(ioRequestContext?.CanonicObjectNameCache ?? new SingleThreadCanonicObjectNameCache(), ref builder);

            return builder.ToCanonicObjectPath();
        }
        protected void AppendToPath(ICanonicElementCache cache, ref CanonicObjectPathBuilder builder)
        {
            if (m_Parent != null)
            {
                m_Parent.AppendToPath(cache, ref builder);
                builder.Append(cache, Name);
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: Report error but don't crash
                    //Debug.Assert((m_Handles == null) || (m_Handles.Count == 0));
                    
                    List<HandleWrapper>? handles = m_Handles;

                    m_Handles = null;

                    if (handles != null)
                    {
                        foreach (HandleWrapper handle in handles)
                        {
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

        internal virtual IoRequestResult GetEnumInfo(IoRequestContext context, out VolumeObjectEnumInfo info)
        {
            //return new VolumeObjectEnumInfo()
            //{
            //    Attributes = AttributesUnsafe,
            //    Size = 0,
            //    Name = Name.Original,
            //}

            throw new NotImplementedException();
        }

        internal virtual SystemErrorCode GetSecurityAttributes(IIoRequestContext context, out SecurityAttributes attributes)
        {
            throw new NotImplementedException();
        }
    }
}
