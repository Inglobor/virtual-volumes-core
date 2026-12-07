using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Common;


namespace WW.VV.Layers.Static
{
    internal abstract class ChildNode : IDisposable, INamedObject
    {
        protected Layer m_Layer;

        public Layer Layer => m_Layer;
        public CanonicObjectName Name { get; protected set; }

        protected DirectoryNode? m_Parent;

        private List<HandleWrapper>? m_Handles;

        private readonly object m_DbgLock = new();

        /// <summary>
        /// If set the node represents deleted content.
        /// </summary>
        protected bool m_IsDeletedObject;
        private bool disposedValue;

        public abstract uint ObjectID { get; }
        protected ulong FullObjectID => (ObjectID | m_Layer.ObjectID);

        public ChildNode(Layer layer, DirectoryNode? parent, CanonicObjectName name)
        {
            m_Layer = layer;
            m_Parent = parent;

            Name = name;
        }

        internal IVolumeObjectInfo? TryPreCreateHandle(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult, uint depth)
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

                default:
                    throw new NotImplementedException();
            }

            // Try grant the handle & result per existing handles
            HandleWrapper newHandle = null;

            if (Monitor.TryEnter(m_DbgLock) == false)
            {
                //Debugger.Break();

                //Debug.Assert(false, "Unexpected concurrency");
                Monitor.Enter(m_DbgLock);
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
                        if (((shareMode & VoShareModeX.Read) != VoShareModeX.Read) && ((handle.AccessFlags & VoAccessFlags.AnyContentRead) != 0))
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

                newHandle = new HandleWrapper()
                {
                    AccessFlags = accessFlags,
                    ShareMode = shareMode,
                    Disposition = disposition,
                    Options = options,
                    m_Owner = this,
                    Pending = true,
                };

                m_Handles.Add(newHandle);
            }
            finally
            {
                Monitor.Exit(m_DbgLock);
            }

            return newHandle;
        }

        internal void ReleaseHandle(HandleWrapper handleWrapper)
        {
            if (Monitor.TryEnter(m_DbgLock) == false)
            {
                //Debugger.Break();

                //Debug.Assert(false, "Unexpected concurrency");
                Monitor.Enter(m_DbgLock);
            }

            try
            {
                m_Handles.Remove(handleWrapper);
            }
            finally
            {
                Monitor.Exit(m_DbgLock);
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


        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: Report error but don't crash
                    //Debug.Assert((m_Handles == null) || (m_Handles.Count == 0));
                    m_Handles?.Clear();
                    m_Handles = null;

                    m_Layer = null;
                    m_Parent = null;
                }

                disposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        internal abstract IoRequestResult GetEnumInfo(IoRequestContext ioRequestContext, out VolumeObjectEnumInfo info);
    }
}
