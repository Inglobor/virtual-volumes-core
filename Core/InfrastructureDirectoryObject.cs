using Microsoft.Extensions.Logging;

using System.Diagnostics;

using WW.VV.Common.Paths;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Common;
using System.Net.NetworkInformation;

namespace WW.VV.Core
{
    /// <summary>
    /// Represents directory object forced by layer layout - that is a directory which needs to exist in volume since a layer exists underneath it.
    /// </summary>
    partial class InfrastructureDirectoryObject: INamedObject
    {
        internal uint Depth => (m_Parent == null) ? 0 : 1 + m_Parent.Depth;
        internal string FullPath => (m_Parent == null) ? string.Empty : (m_Parent.FullPath + $"/{Name}");

        /// <summary>
        /// Identifier of the object.
        /// </summary>
        public CanonicObjectName Name { get; init; }

        /// <summary>
        /// Child IDOs, if any.
        /// </summary>
        private Dictionary<CanonicObjectName, InfrastructureDirectoryObject> m_Children;

        /// <summary>
        /// Layers which cover this IDO.
        /// </summary>
        /// <remarks>
        /// The list instance is immutable to allow lockless access.
        /// </remarks>
        private volatile List<LayerIDOContext> m_Layers;

        internal IList<LayerIDOContext> Layers => m_Layers;

        private readonly InfrastructureDirectoryObject? m_Parent;
        private readonly InfrastructureDirectoryObject m_Root;
        private readonly Volume m_Volume;

        public Volume Volume => m_Volume;

        private readonly ulong m_ObjectID;

        public InfrastructureDirectoryObject(Volume volume, InfrastructureDirectoryObject? parent)
        {
            m_Volume = volume;

            m_Parent = parent;
            m_Root = parent ?? this;

            while (m_Root.m_Parent != null)
            {
                m_Root = m_Root.m_Parent;
            }

            m_ObjectID = Volume.GetObjectID();
        }

        public InfrastructureDirectoryObject(Volume volume, InfrastructureDirectoryObject parent, CanonicObjectName name):
            this(volume, parent)
        {
            Name = name;
        }

        internal IVolumeObjectAccessor? GetVolumeObjectAccessor(IoRequestContext context, CanonicObjectPath path, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, LayerBase? startAfterLayer, ref VOAQueryResult queryResult)
        {
            queryResult.SystemErrorCode = SystemErrorCode.Success;

            return GetVolumeObjectAccessor(context, path?.Root, accessFlags, shareMode, disposition, options, startAfterLayer, path, 0, ref queryResult);
        }
        protected IVolumeObjectAccessor? GetVolumeObjectAccessor(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint pathDepth, ref VOAQueryResult queryResult)
        {
            // It would be great to be able to allow write-layer overloads on this
            
            // Follow the path through child IDOs; if current element is the last one check whether any layer has an entry for it, and only use child IDO if not.
            if (pathElement == null)
            {
                // This is the entry
                // TODO: Is this case ever valid? Even for accessing "the root" ~ volume?
                //   Yes this case is valid - e.g. when accessing dir on mount path of a layer.
                //return this.CreateHandleAccessor(context, accessFlags, shareMode, disposition, options);
                //Debug.Assert(false);
            }

            if ((pathElement != null) && (m_Children != null) && (m_Children.TryGetValue(pathElement.Content, out InfrastructureDirectoryObject? childIDO)))
            {
                // There's a child -> lock it
                if (context.HLocks.Peek().BoundContext.Depth == Depth && context.HLocks.Peek().Mode != LockMode.Write)
                {
                    context.LockHierarchySubNode(pathElement.Content, LockMode.Read);
                }

                // I want to descend and I can descend
                return childIDO.GetVolumeObjectAccessor(context, pathElement.Next, accessFlags, shareMode, disposition, options, startAfterLayer, path, pathDepth + 1, ref queryResult);
            }

            // else - Can't go deeper for whatever reason, get accessor from local layers

            return disposition switch
            {
                VoCreationDispositionX.OpenExisting => GetAccessorFromLocalLayers_OpenExisting(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, pathDepth, ref queryResult),
                VoCreationDispositionX.OpenAlways => GetAccessorFromLocalLayers_OpenAlways(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, pathDepth, ref queryResult),
                VoCreationDispositionX.CreateNew => GetAccessorFromLocalLayers_CreateNew(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, pathDepth, ref queryResult),
                VoCreationDispositionX.CreateAlways => GetAccessorFromLocalLayers_CreateAlways(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, pathDepth, ref queryResult),
                VoCreationDispositionX.TruncateExisting => GetAccessorFromLocalLayers_TruncateExisting(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, pathDepth, ref queryResult),
                // TODO: Make sure I return some sort of "unsupported" status code
                _ => GetUnsupportedAccessor(ref queryResult)
            };
        }

        internal void GetChildIDOs(IoRequestContext ioRequestContext, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos)
        {
            if (m_Children != null)
            {
                foreach (var child in m_Children)
                {
                    infos[child.Key] = child.Value.GetEnumInfo(ioRequestContext);
                }
            }
        }

        private VolumeObjectEnumInfo GetEnumInfo(IoRequestContext ioRequestContext)
        {
            return new VolumeObjectEnumInfo()
            {
                Attributes = (uint)FileAttributes.Directory,
                Size = 0,
                Name = Name?.Original.Name ?? String.Empty,
                CreationTime = m_Volume.CreationTime,
                LastAccessTime = m_Volume.CreationTime,
                LastWriteTime = m_Volume.CreationTime,
                Id = ObjectID,
                Object = this
            };
        }

        private static IVolumeObjectAccessor? GetUnsupportedAccessor(ref VOAQueryResult queryResult)
        {
            queryResult = new()
            {
                SystemErrorCode = SystemErrorCode.InvalidFunction
            };

            return null;
        }
        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_OpenExisting(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint currentDepth, ref VOAQueryResult queryResult)
        {
            IVolumeObjectAccessor? result = GetAccessorFromLocalLayers_OpenExisting_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out bool upgradeLock, out uint lockUpgradeDepth);

            if (upgradeLock == false)
            {
                return result;
            }

            // Upgrade the lock!
            CanonicObjectName name = CanonicObjectName.Empty;

            while (context.HLocks.Count > lockUpgradeDepth)
            {
                name = context.HLocks.Peek().BoundContext.Name;
                context.PopHLock(context);
            }

            context.LockHierarchyNode(m_Volume.RootLockContext, name, LockMode.Write);

            return GetAccessorFromLocalLayers_OpenExisting_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out _, out _);
        }

        internal SystemErrorCode MoveFile(IoRequestContext ioRequestContext, LayerBase layer, IVolumeObjectAccessor sourceAccessor, bool replaceIfExists, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot)
        {
            // I need a lock here - R is enough if both paths have the same element here, W otherwise.
            // I currently don't support moving stuff between layers -> I need to switch to "move within layer" as soon as I see the layer in local layers

            // I know I either own lock for the parent or there's no parent (= not possible to nuke) -> it's enough to ask for the lock here
            // If immediate prefix matches I don't need the lock on > current < node (= root here)
            if ((ioRequestContext.HLocks.Count == 0) || (ioRequestContext.HLocks.Peek().Mode == LockMode.Read))
            {
                bool immediateMatches = sourcePathPivot.Content.Equals(targetPathPivot.Content);
                bool nextMatches = immediateMatches && (sourcePathPivot.Next?.Equals(targetPathPivot.Next) ?? false);
             
                LockMode lockMode = (immediateMatches && nextMatches) ? LockMode.Read : LockMode.Write;

                ioRequestContext.LockHierarchyNode(m_Volume.RootLockContext, Name, lockMode);
            }

            if (m_Layers[(int) layer.Order].SinkDepth == 0)
            {
                // The layer starts here -> delve into it
                return layer.MoveFileWithHLs(ioRequestContext, layer, sourceAccessor, replaceIfExists, sourcePathPivot, targetPathPivot);
            }

            if (sourcePathPivot.Content.Equals(targetPathPivot.Content) == false)
            {
                return SystemErrorCode.NotSupported;
            }

            Debug.Assert(sourcePathPivot.Next != null);
            Debug.Assert(targetPathPivot.Next != null);

            return m_Children[sourcePathPivot.Content].MoveFile(ioRequestContext, layer, sourceAccessor, replaceIfExists, sourcePathPivot.Next, targetPathPivot.Next);
        }

        internal SystemErrorCode MoveDirectory(IoRequestContext ioRequestContext, LayerBase layer, IVolumeObjectAccessor sourceAccessor, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot)
        {
            // I need a lock here - R is enough if both paths have the same element here, W otherwise.
            // I currently don't support moving stuff between layers -> I need to switch to "move within layer" as soon as I see the layer in local layers

            // I know I either own lock for the parent or there's no parent (= not possible to nuke) -> it's enough to ask for the lock here
            // If immediate prefix matches I don't need the lock on > current < node (= root here)
            if ((ioRequestContext.HLocks.Count == 0) || (ioRequestContext.HLocks.Peek().Mode == LockMode.Read))
            {
                bool immediateMatches = sourcePathPivot.Content.Equals(targetPathPivot.Content);
                bool nextMatches = immediateMatches && (sourcePathPivot.Next?.Equals(targetPathPivot.Next) ?? false);

                LockMode lockMode = (immediateMatches && nextMatches) ? LockMode.Read : LockMode.Write;

                ioRequestContext.LockHierarchyNode(m_Volume.RootLockContext, Name, lockMode);
            }

            if (m_Layers[(int)layer.Order].SinkDepth == 0)
            {
                // The layer starts here -> delve into it
                return layer.MoveDirectoryWithHLs(ioRequestContext, layer, sourceAccessor,  sourcePathPivot, targetPathPivot);
            }

            if (sourcePathPivot.Content.Equals(targetPathPivot.Content) == false)
            {
                return SystemErrorCode.NotSupported;
            }

            Debug.Assert(sourcePathPivot.Next != null);
            Debug.Assert(targetPathPivot.Next != null);

            return m_Children[sourcePathPivot.Content].MoveDirectory(ioRequestContext, layer, sourceAccessor, sourcePathPivot.Next, targetPathPivot.Next);
        }

        internal SystemErrorCode DeleteFile(IoRequestContext ioRequestContext, LayerBase layer, CanonicObjectPathElement pathPivot) 
        {
            // I need a lock here - R is enough all the way till parent folder.

            // I know I either own lock for the parent or there's no parent (= not possible to nuke) -> it's enough to ask for the lock here
            // If immediate prefix matches I don't need the lock on > current < node (= root here)
            if ((ioRequestContext.HLocks.Count == 0) || (ioRequestContext.HLocks.Peek().Mode == LockMode.Read))
            {
                LockMode lockMode = ((pathPivot.Next != null) ? LockMode.Read : LockMode.Write);

                ioRequestContext.LockHierarchyNode(m_Volume.RootLockContext, Name, lockMode);
            }

            if (m_Layers[(int)layer.Order].SinkDepth == 0)
            {
                // The layer starts here -> delve into it
                return layer.DeleteFile(ioRequestContext, pathPivot);
            }

            if (pathPivot.Next == null)
            {
                throw new InvalidOperationException("Attempting to delete file from invalid path");
            }

            return m_Children[pathPivot.Content].DeleteFile(ioRequestContext, layer, pathPivot.Next);
        }

        internal SystemErrorCode DeleteDirectory(IoRequestContext ioRequestContext, LayerBase layer, CanonicObjectPathElement pathPivot)
        {
            if ((ioRequestContext.HLocks.Count == 0) || (ioRequestContext.HLocks.Peek().Mode == LockMode.Read))
            {
                LockMode lockMode = ((pathPivot.Next != null) ? LockMode.Read : LockMode.Write);

                ioRequestContext.LockHierarchyNode(m_Volume.RootLockContext, Name, lockMode);
            }

            if (m_Layers[(int)layer.Order].SinkDepth == 0)
            {
                // The layer starts here -> delve into it
                return layer.DeleteDirectory(ioRequestContext, pathPivot);
            }

            if (pathPivot.Next == null)
            {
                throw new InvalidOperationException("Attempting to delete directory from invalid path");
            }

            return m_Children[pathPivot.Content].DeleteDirectory(ioRequestContext, layer, pathPivot.Next);
        }

        internal SystemErrorCode TryMarkDirectoryForDeletion(IoRequestContext ioRequestContext, CanonicObjectPath targetPath, CanonicObjectPathElement pathPivot, LayerBase layer, object targetHint)
        {
            // I need read lock here, not write, since I'm not after structural changes here
            ioRequestContext.LockHierarchyNode(m_Volume.RootLockContext, Name, LockMode.Read);

            if (m_Layers[(int)layer.Order].SinkDepth == 0)
            {
                // The layer starts here -> delve into it
                return layer.TryMarkDirectoryForDeletion(ioRequestContext, pathPivot, targetHint);
            }

            if (pathPivot.Next == null)
            {
                throw new InvalidOperationException("Attempting to delete directory from invalid path");
            }

            return m_Children[pathPivot.Content].TryMarkDirectoryForDeletion(ioRequestContext, targetPath, pathPivot.Next, layer, targetHint);
        }

        private List<IdoHandleWrapper> m_Handles;

        private readonly object m_DbgLock = new();

        internal IVolumeObjectInfo? TryPreCreateHandle(IoRequestContext context, CanonicObjectPathElement? layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult, uint depth)
        {
            switch (disposition)
            {
                case VoCreationDispositionX.OpenExisting:
                    if (ApiHelpers.IsWriteAccess(accessFlags, options))
                    {
                        // Cannot open here, the layer is read only
                        queryResult = new VOIQueryResult
                        {
                            AccessUnsupportedOnLayer = true,
                            ObjectFound = true,
                            ObjectIsFile = false,
                            Depth = depth
                        };

                        return null;
                    }

                    break;

                case VoCreationDispositionX.TruncateExisting:
                    // Cannot open here, the layer is read only
                    queryResult = new VOIQueryResult
                    {
                        ObjectFound = true,
                        ObjectIsFile = false,
                        AccessUnsupportedOnLayer = true,
                        SystemErrorCode = SystemErrorCode.AccessDenied,
                        Depth = depth
                    };

                    return null;

                case VoCreationDispositionX.CreateAlways:

                    // Cannot open here, the layer is read only
                    queryResult = new VOIQueryResult
                    {
                        AccessUnsupportedOnLayer = true,
                        ObjectFound = true,
                        ObjectIsFile = false,
                        SystemErrorCode = SystemErrorCode.AccessDenied,
                        Depth = depth
                    };

                    return null;

                default:
                    throw new NotImplementedException();
            }

            // Try grant the handle & result per existing handles
            IdoHandleWrapper? newHandle = null;

            Monitor.Enter(m_DbgLock);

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
                    m_Handles = new List<IdoHandleWrapper>();
                }

                queryResult = new VOIQueryResult
                {
                    Succesfull = true
                };

                newHandle = new IdoHandleWrapper(this, accessFlags, shareMode, disposition, options);

                m_Handles.Add(newHandle);
            }
            finally
            {
                Monitor.Exit(m_DbgLock);
            }

            return newHandle;
        }

        internal void ReleaseHandle(IdoHandleWrapper handleWrapper)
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
        internal SystemErrorCode GetAttributes(IIoRequestContext ioRequestContext, out FileAttributes attributes)
        {
            attributes = FileAttributes.Directory;

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode GetAttributes(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            attributes.CreationTime = m_Volume.CreationTime.ToInteropFileTime();
            attributes.LastAccessTime = m_Volume.CreationTime.ToInteropFileTime();
            attributes.LastWriteTime = m_Volume.CreationTime.ToInteropFileTime();

            //FillAttributesInternal(ioRequestContext, ref attributes);
            attributes.Attributes = (uint)FileAttributes.Directory;
            attributes.FileSize = 0;
            attributes.AllocationSize = 0;

            attributes.Id = ObjectID;

            return SystemErrorCode.Success;
        }

        public ulong ObjectID => m_ObjectID;

        /// <summary>
        /// Attempts to provide accessor for existing volume object with respect to given criteria. No new logical object can be created as part of the request processing but existing object in read-only layer may get instantiated in writeable layer to satisfy the request. If this is deemed necessary to happen the entire operation is retried with write-level lock on respective hierarchy segment.
        /// </summary>
        /// <remarks>
        /// Instantiation write access retry is performed as full retry since write HLock necessary for the operation can be obtained by different request before being granted to current request, and such a different request can also update content of read-only layer. As such it's not enough to just instantiate and use instantiation target.
        /// </remarks>
        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_OpenExisting_Internal(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath? path, uint currentDepth, ref VOAQueryResult queryResult, out bool upgradeLock, out uint lockUpgradeDepth)
        {
            upgradeLock = false;
            lockUpgradeDepth = 0;

            // TODO: Change this to "first layer to process" FFS

            int startAfterLayerIndex = (startAfterLayer != null ? (int) startAfterLayer.Order : -1);
            LayerBase? derivationContentLayer = null, derivationTargetLayer = null;
            LayerIDOContext? derivationTargetLayerContext = null;
            VOIQueryResult queryResult1;

            bool parentFound = false, targetWithAccessCompatibilityErrorFound = false;
            uint derivationSourceContentDepth = 0, derivationLayerAvailableDepth = 0;

            foreach (var layerContext in m_Layers)
            {
                // TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                if (layerContext.Layer.Order <= startAfterLayerIndex)
                {
                    continue;
                }

                // Try to obtain compatible volume object info
                IVolumeObjectInfo? objectInfo = null;

                if (layerContext.SinkDepth < 0)
                {
                    // That layer itself cannot support the query - it only begins deeper. Instead, the query is to be answered by the IDO itself. Since I'm in IDO and there's layer deeper in there, that layer has its own IDO. I'm not in that IDO because:
                    // - There's no sub-path whatsoever
                    // - The sub-path is pointing to different place than that layer (so I did not choose the sub-IDO for it). And in such case, there is no IDO for said sub-path whatsoever (I would be in it had it existed). Hence I don't need to care about such object - it has to be supported by other objects.

                    // So TL;DR; I should only care for cases where path is "empty" here actually, and I should yield some sort of a handle here (directory, read support only ~ just like static layer)

                    if (pathElement != null)
                    {
                        // Processing path which does not belong to given layer.
                        continue;
                    }
                    else
                    {
                        objectInfo = TryPreCreateHandle(context, null, accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, out queryResult1, currentDepth);
                    }
                }
                else
                {
                    CanonicObjectPathElement? layerPath = CanonicObjectPath.GetSubPath0(path, (uint)((int)currentDepth - layerContext.SinkDepth));

                    objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, false, out queryResult1, (uint) ((int) Depth - layerContext.SinkDepth));
                }

                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (objectInfo != null)
                {
                    if (queryResult1.IsDeleted == true)
                    {
                        Debug.Assert(false, "TODO: Deleted objects should yield flag and not an object");

                        // FSO is actually deleted object -> no point in going deeper
                        derivationContentLayer = layerContext.Layer;
                        // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                        // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.


                        break;
                    }

                    // Object info is valid and is not deleted -> this is the outright response to the query, use it to create accessor. This call is expected to succeed since the TryGet did.
                    // TODO: a) it sucks to re-state the intent here - all the params etc.
                    //       b) for sake of concurrent access to the VOI the lock should not be exclusive -> VOI should remember contexts of pending "locks"
                    //       c) "Unlock" is needed here, perhaps using some armed -> fire policy
                     return objectInfo.GetCompatibleAccessor(context);
                }

                if (queryResult1.IsDeleted == true)
                {
                    // FSO is actually deleted object -> no point in going deeper
                    derivationContentLayer = layerContext.Layer;
                    // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                    // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.


                    break;
                }


                // VOI is not valid, meaning it either isn't supported or request is not compatible
                if (queryResult1.PathError == true)
                {
                    // VOI is not in the layer
                    parentFound |= queryResult1.ParentFound;

                    // If this layer is writeable, it can be used to house derived object
                    if ((derivationTargetLayer == null) && (layerContext.Layer.IsWriteable) && (ApiHelpers.IsWriteAccess(accessFlags, options)))
                    {
                        derivationTargetLayerContext = layerContext;
                        derivationTargetLayer = layerContext.Layer;
                        derivationLayerAvailableDepth = queryResult1.Depth;
                    }
                }
                else if (queryResult1.AccessUnsupportedOnLayer)
                {
                    // VOI exists but cannot be acquired due to access compatibility - this layer can be used as a source though
                    // TODO: Assert/fail on source existing already
                    derivationContentLayer = layerContext.Layer;
                    targetWithAccessCompatibilityErrorFound = true;

                    derivationSourceContentDepth = queryResult1.Depth;

                    break;
                }
                else
                {
                    // It's just incompatible or such
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return null;
                }
            }

            // If the VOI could not be created due to compatibility issue it is possible it can be cloned to writeable backend layer and opened -> try
            if (targetWithAccessCompatibilityErrorFound)
            {
                // May attempt to clone if there's "where"
                Debug.Assert(derivationContentLayer != null);

                if (derivationTargetLayer == null)
                {
                    // No suitable cloning target found, abort with access error
                    queryResult.SystemErrorCode = SystemErrorCode.AccessDenied;

                    return null;
                }

                if (!((context.HLockLevel.Mode == LockMode.Write && context.HLockLevel.Depth <= derivationLayerAvailableDepth) ||
                    (context.HLockLevel.Depth == derivationSourceContentDepth && context.HLockLevel.Mode == LockMode.Read)))
                {
                    Debugger.Break();
                }

                Debug.Assert((context.HLockLevel.Mode == LockMode.Write && context.HLockLevel.Depth <= derivationLayerAvailableDepth) ||
                    (context.HLockLevel.Depth == derivationSourceContentDepth && context.HLockLevel.Mode == LockMode.Read));

                // Per ^ I now own a read lock to the object in question, and read locks to all its ancestors. 
                if ((context.HLockLevel.Mode != LockMode.Write || context.HLockLevel.Depth > derivationLayerAvailableDepth))
                {
                    upgradeLock = true;
                    lockUpgradeDepth = derivationLayerAvailableDepth;

                    return null;
                }

                // Hierarchy locks: here I have write lock to entire path hierarchy all the way down to last object in writeable layer which I was able to find last time around. The object is guaranteed to exist since I own read lock to its parent target object all the time. Owning the write lock means I can instantiate anything on the path here. At the same time I possibly did find all objects to derive from already, might have remembered those...
                bool instantiateResult = derivationTargetLayer.InstantiateFromSource(context, path, derivationContentLayer, Depth);

                // TODO: This is wrong, instantiation can fail!
                // TODO: Why/how can it fail?
                Debug.Assert(instantiateResult);

                // At this point the only thing which can happen is that other request creates/created the instance in parallel/ahead. Since this request owns read locks for the hierarchy the "other" request would only produce the same outcome in the same target layer -> I don't need to worry about looking through the full layer stack again, going into target layer is enough.



                // Try to obtain compatible volume object info
                CanonicObjectPathElement layerPath = path.GetSubPath((uint)((int)currentDepth - derivationTargetLayerContext!.SinkDepth));


                IVolumeObjectInfo objectInfo = derivationTargetLayer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, false, out queryResult1, Depth);

                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (objectInfo != null)
                {
                    Debug.Assert(queryResult1.IsDeleted == false, "This should not be possible per hierarchy locks");

                    // Object info is valid and is not deleted -> this is the outright response to the query, use it to create accessor. This call is expected to succeed since the TryGet did.
                    // TODO: a) it sucks to re-state the intent here - all the params etc.
                    //       b) for sake of concurrent access to the VOI the lock should not be exclusive -> VOI should remember contexts of pending "locks"
                    //       c) "Unlock" is needed here, perhaps using some armed -> fire policy
                    return objectInfo.GetCompatibleAccessor(context);
                }

                Debug.Assert(queryResult1.PathError == false, "This should not be possible per hierarchy locks");

                // It's just incompatible or such
                queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                return null;
            }

            // Cloning not possible/performed -> no luck. Yield error result per information available from above - either parent or target not found
            // Go through layers again and determine whether parent exists
            CanonicObjectPathElement? parentPath = path.GetParentPath(context.CanonicObjectNameCache);

            foreach (var layerContext in m_Layers)
            {
                //// TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                //if (layerContext.Layer.Order <= startAfterLayerIndex)
                //{
                //    continue;
                //}

                // Try to obtain compatible volume object info

                // TODO: Here I _don't_ need to do "try get", just "exists" would be enough
                bool parentExists = false, parentIsDeleted = false;

                if (layerContext.SinkDepth < 0)
                {
                    // That layer itself cannot support the query - it only begins deeper. Instead, the query is to be answered by the IDO itself. Since I'm in IDO and there's layer deeper in there, that layer has its own IDO. I'm not in that IDO because:
                    // - There's no sub-path whatsoever
                    // - The sub-path is pointing to different place than that layer (so I did not choose the sub-IDO for it). And in such case, there is no IDO for said sub-path whatsoever (I would be in it had it existed). Hence I don't need to care about such object - it has to be supported by other objects.

                    // So TL;DR; I should only care for cases where path is "empty" here actually, and I should yield some sort of a handle here (directory, read support only ~ just like static layer)

                    if (pathElement != null)
                    {
                        //Debug.Assert(false, "Unexpected");
                    }
                    else
                    {
                        parentExists = true;
                        parentIsDeleted = false;
                    }
                }
                else
                {
                    CanonicObjectPathElement layerPath = (currentDepth == 0) ? parentPath : parentPath.GetSubPath(currentDepth);

                    IVolumeObjectInfo? objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, VoAccessFlags.ReadAttributes, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.OpenDirectory | VoAccessorOptions.NoAccessor, false, out queryResult1, Depth);

                    if (objectInfo != null)
                    {
                        Volume.Logger.LogCritical("Layer {Name} of type {Type} returned accessor when asked not to.", layerContext.Layer.Name, layerContext.Layer.GetType().FullName);
                        objectInfo?.GetCompatibleAccessor(context).Release(context);
                    }

                    parentExists = queryResult1.ObjectFound;
                    parentIsDeleted = queryResult1.IsDeleted;
                }

                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (parentExists)
                {
                    // TODO: This should be nonsense - I should not get existing deleted parent here!
                    if (parentIsDeleted == false)
                    {
                        parentFound = true;

                        break;
                    }
                    else
                    {
                        // Don't probe down - this one deletes things
                        break;
                    }
                }
                else if (parentIsDeleted)
                {
                    parentFound = false;

                    // Don't probe down - this deleted parent overlays any objects from lower layers
                    break;
                }
            }

            // TODO: !!! Releasing the vessel only, not inner path elements!!! Make that more OBVIOUS
            context.CanonicObjectNameCache.Release2(parentPath);

            queryResult.SystemErrorCode = parentFound ? SystemErrorCode.FileNotFound : SystemErrorCode.PathNotFound;

            return null;
        }

        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_OpenAlways(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint currentDepth, ref VOAQueryResult queryResult)
        {
            IVolumeObjectAccessor? result = GetAccessorFromLocalLayers_OpenAlways_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out bool upgradeLock, out uint lockUpgradeDepth);

            if (upgradeLock == false)
            {
                return result;
            }

            // Upgrade the lock!
            CanonicObjectName name = CanonicObjectName.Empty;

            while (context.HLocks.Count > lockUpgradeDepth)
            {
                name = context.HLocks.Peek().BoundContext.Name;
                context.PopHLock(context);
            }

            context.LockHierarchyNode(m_Volume.RootLockContext, name, LockMode.Write);

            return GetAccessorFromLocalLayers_OpenAlways_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out _, out _);
        }

        /// <summary>
        /// Attempts to provide accessor for volume object with respect to given criteria. The request may end up either just opening existing object or instantiating the object or creating a new object. If either of latter ops is deemed necessary to happen the entire operation is retried with write-level lock on respective hierarchy segment.
        /// </summary>
        /// <remarks>
        /// Instantiation write access retry is performed as full retry since write HLock necessary for the operation can be obtained by different request before being granted to current request, and such a different request can also update content of read-only layer. As such it's not enough to just upgrade and continue.
        /// </remarks>
        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_OpenAlways_Internal(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint currentDepth, ref VOAQueryResult queryResult, out bool upgradeLock, out uint lockUpgradeDepth)
        {
            upgradeLock = false;
            lockUpgradeDepth = 0;

            // TODO: Change this to "first layer to process" FFS

            int startAfterLayerIndex = (startAfterLayer != null ? (int)startAfterLayer.Order : -1);
            LayerBase? derivationContentLayer = null, derivationTargetLayer = null;
            VOIQueryResult queryResult1 = default;
            LayerIDOContext? derivationTargetLayerContext = null;

            bool parentFound = false, targetWithAccessCompatibilityErrorFound = false;
            uint derivationSourceContentDepth = 0, derivationLayerAvailableDepth = 0;

            foreach (var layerContext in m_Layers)
            {
                // TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                if (layerContext.Layer.Order <= startAfterLayerIndex)
                {
                    continue;
                }

                // Try to obtain compatible volume object info
                // Try finding existing entry first
                IVolumeObjectInfo? objectInfo = null;

                if (layerContext.SinkDepth < 0)
                {
                    if (pathElement != null)
                    {
                        // Processing path which does not belong to given layer.
                        continue;
                    }
                    else
                    {
                        Debug.Assert(false, "Check me - not sure about how does this happen");

                        objectInfo = TryPreCreateHandle(context, null, accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, out queryResult1, currentDepth);
                    }
                }
                else
                {
                    CanonicObjectPathElement? layerPath = CanonicObjectPath.GetSubPath0(path, (uint)((int)currentDepth - layerContext.SinkDepth));

                    objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, false, out queryResult1, (uint)((int)Depth - layerContext.SinkDepth));
                }

                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (objectInfo != null)
                {
                    if (queryResult1.IsDeleted == true)
                    {
                        Debug.Assert(false);
                        // FSO is actually deleted object -> no point in going deeper
                        // If there's a layer which can house the FSO, it shall be found in second ("create") pass
                        derivationContentLayer = layerContext.Layer;
                        // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                        // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.

                        break;
                    }

                    // Object info is valid and is not deleted -> this is the outright response to the query, use it to create accessor. This call is expected to succeed since the TryGet did.
                    // TODO: a) it sucks to re-state the intent here - all the params etc.
                    //       b) for sake of concurrent access to the VOI the lock should not be exclusive -> VOI should remember contexts of pending "locks"
                    //       c) "Unlock" is needed here, perhaps using some armed -> fire policy

                    // Using existing file for response -> yield proper result
                    queryResult.SystemErrorCode = SystemErrorCode.AlreadyExists;

                    return objectInfo.GetCompatibleAccessor(context);
                }

                if (queryResult1.IsDeleted == true)
                {
                    parentFound |= queryResult1.ParentFound;

                    // FSO is actually deleted object -> no point in going deeper
                    // If there's a layer which can house the FSO, it shall be found in second ("create") pass
                    derivationContentLayer = layerContext.Layer;
                    // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                    // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.

                    break;
                }

                // VOI is not valid, meaning it either isn't supported or request is not compatible
                if (queryResult1.PathError == true)
                {
                    // VOI is not in the layer
                    parentFound |= queryResult1.ParentFound;

                    // If this layer is writeable, it can be used to house derived object
                    if ((derivationTargetLayer == null) && (layerContext.Layer.IsWriteable) && (ApiHelpers.IsWriteAccess(accessFlags, options)))
                    {
                        derivationTargetLayer = layerContext.Layer;
                        derivationLayerAvailableDepth = queryResult1.Depth;

                        derivationTargetLayerContext = layerContext;
                        derivationTargetLayer = layerContext.Layer;
                        derivationLayerAvailableDepth = queryResult1.Depth;
                    }
                }
                else if (queryResult1.AccessUnsupportedOnLayer)
                {
                    // VOI exists but cannot be acquired due to access compatibility - this layer can be used as a source though
                    // TODO: Assert/fail on source existing already
                    derivationContentLayer = layerContext.Layer;
                    targetWithAccessCompatibilityErrorFound = true;

                    derivationSourceContentDepth = queryResult1.Depth;

                    break;
                }
                else
                {
                    // It's just incompatible or such
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return null;
                }
            }

            // If the VOI could not be created due to compatibility issue it is possible it can be cloned to writeable backend layer and opened -> try

            // TODO: Perhaps this should be extended to also include "parent found on read-only layer which could be instantiated to facilitate creation of respective child object"?

            if (targetWithAccessCompatibilityErrorFound)
            {
                // May attempt to clone if there's "where"
                Debug.Assert(derivationContentLayer != null);

                if (derivationTargetLayer == null)
                {
                    // No suitable cloning target found, abort with access error
                    queryResult.SystemErrorCode = SystemErrorCode.AccessDenied;

                    return null;
                }

                Debug.Assert((context.HLockLevel.Mode == LockMode.Write && context.HLockLevel.Depth <= derivationLayerAvailableDepth) ||
                    (context.HLockLevel.Depth == derivationSourceContentDepth && context.HLockLevel.Mode == LockMode.Read));

                // Per ^ I now own a read lock to the object in question, and read locks to all its ancestors. 
                if ((context.HLockLevel.Mode != LockMode.Write || context.HLockLevel.Depth > derivationLayerAvailableDepth))
                {
                    upgradeLock = true;
                    lockUpgradeDepth = derivationLayerAvailableDepth;

                    return null;
                }

                // Hierarchy locks: here I have write lock to entire path hierarchy all the way down to last object in writeable layer which I was able to find last time around. The object is guaranteed to exist since I own read lock to its parent target object all the time. Owning the write lock means I can instantiate anything on the path here. At the same time I possibly did find all objects to derive from already, might have remembered those...
                bool instantiateResult = derivationTargetLayer.InstantiateFromSource(context, path, derivationContentLayer, Depth);

                // TODO: This is wrong, instantiation can fail!
                Debug.Assert(instantiateResult);

                // At this point the only thing which can happen is that other request creates/created the instance in parallel/ahead. Since this request owns read locks for the hierarchy the "other" request would only produce the same outcome in the same target layer -> I don't need to worry about looking through the full layer stack again, going into target layer is enough.



                // Try to obtain compatible volume object info
                //CanonicObjectPathElement layerPath = path.GetSubPath(currentDepth);
                CanonicObjectPathElement layerPath = path.GetSubPath((uint)((int)currentDepth - derivationTargetLayerContext!.SinkDepth));


                IVolumeObjectInfo objectInfo = derivationTargetLayer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, false, out queryResult1, Depth);

                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (objectInfo != null)
                {
                    Debug.Assert(queryResult1.IsDeleted == false, "This should not be possible per hierarchy locks");

                    // Instantiated => existed already
                    queryResult.SystemErrorCode = SystemErrorCode.AlreadyExists;

                    // Object info is valid and is not deleted -> this is the outright response to the query, use it to create accessor. This call is expected to succeed since the TryGet did.
                    // TODO: a) it sucks to re-state the intent here - all the params etc.
                    //       b) for sake of concurrent access to the VOI the lock should not be exclusive -> VOI should remember contexts of pending "locks"
                    //       c) "Unlock" is needed here, perhaps using some armed -> fire policy
                    return objectInfo.GetCompatibleAccessor(context);
                }

                Debug.Assert(queryResult1.PathError == false, "This should not be possible per hierarchy locks");

                // It's just incompatible or such
                queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                return null;
            }

            // Cloning not possible/performed -> no luck. The file does not exist (yet), but if its parent directory does exist, I can "create" the file since this is "open always" (= create if not there)

            // Check if parent exists
            if (parentFound == false)
            {
                // I don't have any sort of lock for the level where a parent should exist -> fail
                queryResult.SystemErrorCode =  SystemErrorCode.PathNotFound;

                return null;
            }

            if (context.HLockLevel.Mode == LockMode.Read)
            {
                // Lock depth is "at least the parent" but I don't have write lock I want -> upgrade!
                upgradeLock = true;
                lockUpgradeDepth = path.Depth - 1;      // Depth of the parent since I may need to "create" the child object

                return null;
            }

            // I have a write lock to parent object of the target, and the target does not exist

            // TODO: I should consider/test scenario where parent does not exist in writeable layer - do I just "create the path" here? If so creation needs to also instantiate directories as necessary.

            // Go through layers again and do "open always" this time. First pass did not find existing file, parent directory is now defined. The assumption is the only operation to consider would be another concurrent IO on the same file, but that would need to happen on the first writeable layer here -> this call would encounter the same FSO on the same layer now.
            //CanonicObjectPathElement parentPath = path.GetParentPath();

            foreach (var layerContext in m_Layers)
            {
                // TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                if (layerContext.Layer.Order <= startAfterLayerIndex)
                {
                    continue;
                }

                // Try to obtain compatible volume object info
                //CanonicObjectPathElement layerPath = path.GetSubPath(currentDepth);

                //// TODO: I don't like the "create directories on path" here. It smells a bit.

                //VolumeObjectInfo objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.OpenAlways, options, true, out queryResult1, Depth);

                IVolumeObjectInfo? objectInfo = null;

                if (layerContext.SinkDepth < 0)
                {
                    Debug.Assert(false, "Undiscovered country, think about me");

                    // From other locations:
                    // That layer itself cannot support the query - it only begins deeper. Instead, the query is to be answered by the IDO itself. Since I'm in IDO and there's layer deeper in there, that layer has its own IDO. I'm not in that IDO because:
                    // - There's no sub-path whatsoever
                    // - The sub-path is pointing to different place than that layer (so I did not choose the sub-IDO for it). And in such case, there is no IDO for said sub-path whatsoever (I would be in it had it existed). Hence I don't need to care about such object - it has to be supported by other objects.

                    // So TL;DR; I should only care for cases where path is "empty" here actually, and I should yield some sort of a handle here (directory, read support only ~ just like static layer)

                    //if (pathElement != null)
                    //{
                    //}
                    //else
                    //{
                    //    parentExists = true;
                    //    isDeleted = false;
                    //}
                }
                else
                {
                    CanonicObjectPathElement layerPath = path.GetSubPath((uint)((int)currentDepth - layerContext.SinkDepth));

                    objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.CreateAlways, options, true, out queryResult1, Depth);
                }



                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (objectInfo != null)
                {
                    // !!! TODO: Re-structure to avoid having to deal with this on multiple places
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    // Instantiated => existed already
                    //queryResult.SystemErrorCode = SystemErrorCode.AlreadyExists;

                    return objectInfo.GetCompatibleAccessor(context);
                }
            }

            queryResult.SystemErrorCode = parentFound ? SystemErrorCode.FileNotFound : SystemErrorCode.PathNotFound;

            return null;
        }

        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_CreateNew(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint currentDepth, ref VOAQueryResult queryResult)
        {
            IVolumeObjectAccessor? result = GetAccessorFromLocalLayers_CreateNew_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out bool upgradeLock, out uint lockUpgradeDepth);

            if (upgradeLock == false)
            {
                return result;
            }

            // Upgrade the lock!
            CanonicObjectName name = CanonicObjectName.Empty;

            while (context.HLocks.Count > lockUpgradeDepth)
            {
                name = context.HLocks.Peek().BoundContext.Name;
                context.PopHLock(context);
            }

            context.LockHierarchyNode(m_Volume.RootLockContext, name, LockMode.Write);

            return GetAccessorFromLocalLayers_CreateNew_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out _, out _);
        }
        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_CreateNew_Internal(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint currentDepth, ref VOAQueryResult queryResult, out bool upgradeLock, out uint lockUpgradeDepth)
        {
            // ##
            upgradeLock = false;
            lockUpgradeDepth = 0;

            int startAfterLayerIndex = (startAfterLayer != null ? (int) startAfterLayer.Order : -1);
            VOIQueryResult queryResult1 = default;
            bool parentFound = false;

            foreach (var layerContext in m_Layers)
            {
                // TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                if (layerContext.Layer.Order <= startAfterLayerIndex)
                {
                    continue;
                }

                // Try to obtain compatible volume object info
                // Try finding existing entry first
                IVolumeObjectInfo? objectInfo = null;

                if (layerContext.SinkDepth < 0)
                {
                    // That layer itself cannot support the query - it only begins deeper. Instead, the query is to be answered by the IDO itself. Since I'm in IDO and there's layer deeper in there, that layer has its own IDO. I'm not in that IDO because:
                    // - There's no sub-path whatsoever
                    // - The sub-path is pointing to different place than that layer (so I did not choose the sub-IDO for it). And in such case, there is no IDO for said sub-path whatsoever (I would be in it had it existed). Hence I don't need to care about such object - it has to be supported by other objects.

                    // So TL;DR; I should only care for cases where path is "empty" here actually, and I should yield some sort of a handle here (directory, read support only ~ just like static layer)

                    if (pathElement != null)
                    {
                        // Processing path which does not belong to given layer.
                        continue;
                    }
                    else
                    {
                        Debug.Assert(false, "Check me - not sure about how does this happen");
                        objectInfo = TryPreCreateHandle(context, null, accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, out queryResult1, currentDepth);
                    }
                }
                else
                {
                    CanonicObjectPathElement layerPath = path.GetSubPath((uint)((int)currentDepth - layerContext.SinkDepth));
                    //CanonicObjectPathElement layerPath = (currentDepth == 0) ? parentPath : parentPath.GetSubPath(currentDepth);
                    CanonicObjectPathElement layerPath1 = path.GetSubPath(currentDepth);

                    objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, false, out queryResult1, (uint)((int)Depth - layerContext.SinkDepth));
                }

                LayerBase derivationContentLayer;
                LayerBase? derivationTargetLayer = null;

                if (objectInfo != null)
                {
                    if (queryResult1.IsDeleted == true)
                    {
                        Debug.Assert(false, "TODO: Deleted objects should yield flag and not an object");

                        // FSO is actually deleted object -> no point in going deeper.
                        // I can create the file in second pass aparently.

                        // If there's a layer which can house the FSO, it shall be found in second ("create") pass
                        derivationContentLayer = layerContext.Layer;
                        // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                        // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.

                        break;
                    }

                    // Object info is valid and is not deleted -> this is the outright response to the query, use it to reject
                    objectInfo.GetCompatibleAccessor(context).Release(context);

                    // Using existing file for response -> yield proper result
                    if ((options & VoAccessorOptions.OpenDirectory) == VoAccessorOptions.OpenDirectory)
                    {
                        queryResult.SystemErrorCode = SystemErrorCode.AlreadyExists;
                    }
                    else
                    {
                        queryResult.SystemErrorCode = SystemErrorCode.FileExists;
                    }

                    return null;
                }

                if (queryResult1.IsDeleted == true)
                {
                    // FSO is actually deleted object -> no point in going deeper.
                    // I can create the file in second pass aparently.

                    // If there's a layer which can house the FSO, it shall be found in second ("create") pass
                    derivationContentLayer = layerContext.Layer;
                    // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                    // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.

                    break;
                }

                // VOI is not valid, meaning it either isn't supported or request is not compatible
                if (queryResult1.PathError == true)
                {
                    // VOI is not in the layer
                    parentFound |= queryResult1.ParentFound;

                    // If this layer is writeable, it can be used to house derived object
                    if ((derivationTargetLayer == null) && (layerContext.Layer.IsWriteable) && (ApiHelpers.IsWriteAccess(accessFlags, options)))
                    {
                        //derivationTargetLayer = layerContext.Layer;
                    }
                }
                else if (queryResult1.AccessUnsupportedOnLayer)
                {
                    // VOI exists but cannot be acquired due to access compatibility (`CreateNew`). The request can never succeed as deriving a file would not make `CreateNew` succeed -> fail the request completely
                    if ((options & VoAccessorOptions.OpenDirectory) == VoAccessorOptions.OpenDirectory)
                    {
                        queryResult.SystemErrorCode = SystemErrorCode.AlreadyExists;
                    }
                    else
                    {
                        queryResult.SystemErrorCode = SystemErrorCode.FileExists;
                    }

                    return null;
                }
                else
                {
                    // It's just incompatible or such
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return null;
                }
            }

            VOAQueryResult queryResultParentDir = new();
            CanonicObjectPath parentPath = path.GetParentPath2();
            IVolumeObjectAccessor? parentDirectory = m_Root.GetVolumeObjectAccessor(context, parentPath, VoAccessFlags.Synchronize, VoShareModeX.Read | VoShareModeX.Write, VoCreationDispositionX.OpenExisting, VoAccessorOptions.OpenDirectory, startAfterLayer, ref queryResultParentDir);

            if (parentDirectory == null)
            {
                // Parent is not available -> stop the effort
                queryResult.SystemErrorCode = SystemErrorCode.PathNotFound;

                return null;
            }

            // Parent is now present and guarded against deletion


            // If the VOI could not be created due to compatibility issue it is possible it can be cloned to writeable backend layer and opened -> try

            // TODO: Cloning!


            // Cloning not possible/performed -> no luck. Yield error result per information available from above - either parent or target not found


            // Go through layers again and do "open always" this time. First pass did not find existing file, parent directory is now defined. The assumption is the only operation to consider would be another concurrent IO on the same file, but that would need to happen on the first writeable layer here -> this call would encounter the same FSO on the same layer now.
            foreach (var layerContext in m_Layers)
            {
                // TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                if (layerContext.Layer.Order <= startAfterLayerIndex)
                {
                    continue;
                }

                // Try to obtain compatible volume object info
                //CanonicObjectPathElement layerPath = path.GetSubPath(currentDepth);

                //// TODO: I don't like the "create directories on path" here. It smells.

                //VolumeObjectInfo objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.CreateNew, options, true, out queryResult1, Depth);

                IVolumeObjectInfo? objectInfo = null;

                if (layerContext.SinkDepth < 0)
                {
                    Debug.Assert(false, "Undiscovered country, think about me");

                    // From other locations:
                    // That layer itself cannot support the query - it only begins deeper. Instead, the query is to be answered by the IDO itself. Since I'm in IDO and there's layer deeper in there, that layer has its own IDO. I'm not in that IDO because:
                    // - There's no sub-path whatsoever
                    // - The sub-path is pointing to different place than that layer (so I did not choose the sub-IDO for it). And in such case, there is no IDO for said sub-path whatsoever (I would be in it had it existed). Hence I don't need to care about such object - it has to be supported by other objects.

                    // So TL;DR; I should only care for cases where path is "empty" here actually, and I should yield some sort of a handle here (directory, read support only ~ just like static layer)

                    //if (pathElement != null)
                    //{
                    //}
                    //else
                    //{
                    //    parentExists = true;
                    //    isDeleted = false;
                    //}
                }
                else
                {
                    CanonicObjectPathElement layerPath = path.GetSubPath((uint)((int)currentDepth - layerContext.SinkDepth));

                    objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.CreateNew, options, true, out queryResult1, Depth);

                    if (queryResult1.UpgradeLock)
                    {
                        Debug.Assert(objectInfo == null);

                        upgradeLock = true;
                        lockUpgradeDepth = queryResult1.Depth;

                        return null;
                    }
                }

                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (objectInfo != null)
                {
                    // !!! TODO: Re-structure to avoid having to deal with this on multiple places
                    parentDirectory.Release(context);
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return objectInfo.GetCompatibleAccessor(context);
                }
            }

            queryResult.SystemErrorCode = parentFound ? SystemErrorCode.FileNotFound : SystemErrorCode.PathNotFound;

            // !!! TODO: Re-structure to avoid having to deal with this on multiple places
            parentDirectory.Release(context);

            return null;
        }
        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_CreateAlways(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint currentDepth, ref VOAQueryResult queryResult)
        {
            IVolumeObjectAccessor? result = GetAccessorFromLocalLayers_CreateAlways_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out bool upgradeLock, out uint lockUpgradeDepth);

            if (upgradeLock == false)
            {
                return result;
            }

            // Upgrade the lock!
            CanonicObjectName name = CanonicObjectName.Empty;

            while (context.HLocks.Count > lockUpgradeDepth)
            {
                name = context.HLocks.Peek().BoundContext.Name;
                context.PopHLock(context);
            }

            context.LockHierarchyNode(m_Volume.RootLockContext, name, LockMode.Write);

            return GetAccessorFromLocalLayers_CreateAlways_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out _, out _);
        }

        /// <summary>
        /// Attempts to provide accessor for volume object with respect to given criteria. The request may end up either just opening existing object or instantiating the object or creating a new object. If either of latter ops is deemed necessary to happen the entire operation is retried with write-level lock on respective hierarchy segment.
        /// </summary>
        /// <remarks>
        /// Instantiation write access retry is performed as full retry since write HLock necessary for the operation can be obtained by different request before being granted to current request, and such a different request can also update content of read-only layer. As such it's not enough to just upgrade and continue.
        /// </remarks>
        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_CreateAlways_Internal(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint currentDepth, ref VOAQueryResult queryResult, out bool upgradeLock, out uint lockUpgradeDepth)
        {
            // ##
            upgradeLock = false;
            lockUpgradeDepth = 0;

            int startAfterLayerIndex = (startAfterLayer != null ? (int)startAfterLayer.Order : -1);
            VOIQueryResult queryResult1 = default;

            bool parentFound = false, targetWithAccessCompatibilityErrorFound = false;
            LayerBase? derivationContentLayer = null;
            LayerBase? derivationTargetLayer = null;
            LayerIDOContext? derivationTargetLayerContext = null;
            uint derivationSourceContentDepth = 0, derivationLayerAvailableDepth = 0;

            foreach (var layerContext in m_Layers)
            {
                // TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                if (layerContext.Layer.Order <= startAfterLayerIndex)
                {
                    continue;
                }

                // Try to obtain compatible volume object info
                // Try finding existing entry first
                IVolumeObjectInfo? objectInfo = null;

                if (layerContext.SinkDepth < 0)
                {
                    if (pathElement != null)
                    {
                        // Processing path which does not belong to given layer.
                        continue;
                    }
                    else
                    {
                        Debug.Assert(false, "Check me - not sure about how does this happen");

                        objectInfo = TryPreCreateHandle(context, null, accessFlags, shareMode, VoCreationDispositionX.TruncateExisting, options, out queryResult1, currentDepth);
                    }
                }
                else
                {
                    //CanonicObjectPathElement layerPath = path.GetSubPath((uint)((int)currentDepth - layerContext.SinkDepth));
                    CanonicObjectPathElement? layerPath = CanonicObjectPath.GetSubPath0(path, (uint)((int)currentDepth - layerContext.SinkDepth));

                    objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.TruncateExisting, options, false, out queryResult1, (uint)((int)Depth - layerContext.SinkDepth));
                }

                if (objectInfo != null)
                {
                    if (queryResult1.IsDeleted == true)
                    {
                        Debug.Assert(false, "TODO: Deleted objects should yield flag and not an object");

                        // FSO is actually deleted object -> no point in going deeper.
                        // I can create the file in second pass aparently.

                        // If there's a layer which can house the FSO, it shall be found in second ("create") pass
                        derivationContentLayer = layerContext.Layer;
                        derivationSourceContentDepth = queryResult1.Depth;

                        // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                        // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.

                        break;
                    }

                    // Object info is valid and is not deleted -> this is the outright response to the query

                    // Using existing file for response -> yield proper result
                    queryResult.SystemErrorCode = SystemErrorCode.AlreadyExists;

                    return objectInfo.GetCompatibleAccessor(context);
                }

                if (queryResult1.IsDeleted == true)
                {
                    // FSO is actually deleted object -> no point in going deeper.
                    // I can create the file in second pass aparently.

                    // If there's a layer which can house the FSO, it shall be found in second ("create") pass
                    derivationContentLayer = layerContext.Layer;
                    derivationSourceContentDepth = queryResult1.Depth;

                    // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                    // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.

                    break;
                }

                // VOI is not valid, meaning it either isn't supported or request is not compatible
                if (queryResult1.PathError == true)
                {
                    // VOI is not in the layer
                    parentFound |= queryResult1.ParentFound;

                    // If this layer is writeable, it can be used to house derived object
                    if ((derivationTargetLayer == null) && (layerContext.Layer.IsWriteable))
                    {
                        derivationTargetLayerContext = layerContext;
                        derivationTargetLayer = layerContext.Layer;
                        derivationLayerAvailableDepth = queryResult1.Depth;
                    }
                }
                else if (queryResult1.AccessUnsupportedOnLayer)
                {
                    // VOI exists but cannot be acquired due to access compatibility - this layer can be used as a source though
                    // TODO: Assert/fail on source existing already
                    derivationContentLayer = layerContext.Layer;
                    targetWithAccessCompatibilityErrorFound = true;
                    derivationSourceContentDepth = queryResult1.Depth;

                    break;
                }
                else
                {
                    // It's just incompatible or such
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return null;
                }
            }

            // File is not there or is not writeable (cannot be truncated) on its current layer -> lock parent folder and clone if needed/...
            // Note: if the file exists and can be derived it is not obvious whether new file should have relation to it (such as the same object ID). I currently assume the relation should be there -> the file gets instantiated in writeable layer and then regular "CreateAlways" is evaluated there

            // ##

            // If the VOI could not be created due to compatibility issue it is possible it can be cloned to writeable backend layer and opened -> try
            if (targetWithAccessCompatibilityErrorFound)
            {
                // May attempt to clone if there's "where"
                Debug.Assert(derivationContentLayer != null);

                if (derivationTargetLayer == null)
                {
                    // No suitable cloning target found, abort with access error
                    queryResult.SystemErrorCode = SystemErrorCode.AccessDenied;

                    return null;
                }

                Debug.Assert((context.HLockLevel.Mode == LockMode.Write && context.HLockLevel.Depth <= derivationLayerAvailableDepth) ||
                    (context.HLockLevel.Depth == derivationSourceContentDepth && context.HLockLevel.Mode == LockMode.Read));

                // Per ^ I now own a read lock to the object in question, and read locks to all its ancestors. 
                if ((context.HLockLevel.Mode != LockMode.Write || context.HLockLevel.Depth > derivationLayerAvailableDepth))
                {
                    upgradeLock = true;
                    lockUpgradeDepth = derivationLayerAvailableDepth;

                    return null;
                }

                // Hierarchy locks: here I have write lock to entire path hierarchy all the way down to last object in writeable layer which I was able to find last time around. The object is guaranteed to exist since I own read lock to its parent target object all the time. Owning the write lock means I can instantiate anything on the path here. At the same time I possibly did find all objects to derive from already, might have remembered those...
                bool instantiateResult = derivationTargetLayer.InstantiateFromSource(context, path, derivationContentLayer, Depth);

                // TODO: This is wrong, instantiation can fail!
                // TODO: Why/how can it fail? What do I do if it does?
                Debug.Assert(instantiateResult);

                // At this point the only thing which can happen is that other request creates/created the instance in parallel/ahead. Since this request owns read locks for the hierarchy the "other" request would only produce the same outcome in the same target layer -> I don't need to worry about looking through the full layer stack again, going into target layer is enough.
                // ^ This is bullshit in this context with HLocks. This request owns write HLocks here so there cannot be any "concurrent success" here.
                // At the same time it's right to assume I only need to look within this current layer when instantiation was done, since this layer is the only place where target content can be.


                // Try to obtain compatible volume object info
                CanonicObjectPathElement layerPath = path.GetSubPath((uint)((int)currentDepth - derivationTargetLayerContext!.SinkDepth));


                IVolumeObjectInfo objectInfo = derivationTargetLayer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.CreateAlways, options, false, out queryResult1, Depth);

                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (objectInfo != null)
                {
                    Debug.Assert(queryResult1.IsDeleted == false, "This should not be possible per hierarchy locks");

                    // Object info is valid and is not deleted -> this is the outright response to the query, use it to create accessor. This call is expected to succeed since the TryGet did.
                    // TODO: a) it sucks to re-state the intent here - all the params etc.
                    //       b) for sake of concurrent access to the VOI the lock should not be exclusive -> VOI should remember contexts of pending "locks"
                    //       c) "Unlock" is needed here, perhaps using some armed -> fire policy


                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;
                    //queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return objectInfo.GetCompatibleAccessor(context);
                }

                Debug.Assert(queryResult1.PathError == false, "This should not be possible per hierarchy locks");

                // It's just incompatible or such
                queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                return null;
            }

            // Cloning not feasible -> go through layers again and do "open always" this time. First pass did not find existing file, parent directory is now defined. The assumption is the only operation to consider would be another concurrent IO on the same file, but that would need to happen on the first writeable layer here -> this call would encounter the same FSO on the same layer now.
            foreach (var layerContext in m_Layers)
            {
                // TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                if (layerContext.Layer.Order <= startAfterLayerIndex)
                {
                    continue;
                }

                // Try to obtain compatible volume object info
                //                CanonicObjectPathElement layerPath = path.GetSubPath(currentDepth);


                IVolumeObjectInfo? objectInfo = null;

                if (layerContext.SinkDepth < 0)
                {
                    Debug.Assert(false, "Undiscovered country, think about me");

                    // From other locations:
                    // That layer itself cannot support the query - it only begins deeper. Instead, the query is to be answered by the IDO itself. Since I'm in IDO and there's layer deeper in there, that layer has its own IDO. I'm not in that IDO because:
                    // - There's no sub-path whatsoever
                    // - The sub-path is pointing to different place than that layer (so I did not choose the sub-IDO for it). And in such case, there is no IDO for said sub-path whatsoever (I would be in it had it existed). Hence I don't need to care about such object - it has to be supported by other objects.

                    // So TL;DR; I should only care for cases where path is "empty" here actually, and I should yield some sort of a handle here (directory, read support only ~ just like static layer)

                    //if (pathElement != null)
                    //{
                    //}
                    //else
                    //{
                    //    parentExists = true;
                    //    isDeleted = false;
                    //}
                }
                else
                {
                    CanonicObjectPathElement layerPath = path.GetSubPath((uint)((int)currentDepth - layerContext.SinkDepth));

                    objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.CreateAlways, options, true, out queryResult1, Depth);

                    if (queryResult1.UpgradeLock)
                    {
                        Debug.Assert(objectInfo == null);

                        upgradeLock = true;
                        lockUpgradeDepth = queryResult1.Depth;

                        return null;
                    }
                }


                // TODO: I don't like the "create directories on path" here. It smells.


                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (objectInfo != null)
                {
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return objectInfo.GetCompatibleAccessor(context);
                }

                if (queryResult1.ObjectFound == true)
                {
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return null;
                }
            }

            queryResult.SystemErrorCode = parentFound ? SystemErrorCode.FileNotFound : SystemErrorCode.PathNotFound;

            return null;
        }
        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_TruncateExisting(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint currentDepth, ref VOAQueryResult queryResult)
        {
            IVolumeObjectAccessor? result = GetAccessorFromLocalLayers_TruncateExisting_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out bool upgradeLock, out uint lockUpgradeDepth);

            if (upgradeLock == false)
            {
                return result;
            }

            // Upgrade the lock!
            CanonicObjectName name = CanonicObjectName.Empty;

            while (context.HLocks.Count > lockUpgradeDepth)
            {
                name = context.HLocks.Peek().BoundContext.Name;
                context.PopHLock(context);
            }

            context.LockHierarchyNode(m_Volume.RootLockContext, name, LockMode.Write);

            return GetAccessorFromLocalLayers_TruncateExisting_Internal(context, pathElement, accessFlags, shareMode, options, startAfterLayer, path, currentDepth, ref queryResult, out _, out _);
        }
        private IVolumeObjectAccessor? GetAccessorFromLocalLayers_TruncateExisting_Internal(IoRequestContext context, CanonicObjectPathElement? pathElement, VoAccessFlags accessFlags, VoShareModeX shareMode, VoAccessorOptions options, LayerBase? startAfterLayer, CanonicObjectPath path, uint currentDepth, ref VOAQueryResult queryResult, out bool upgradeLock, out uint lockUpgradeDepth)
        {
            upgradeLock = false;
            lockUpgradeDepth = 0;

            if ((accessFlags & VoAccessFlags.GenericWrite) != VoAccessFlags.GenericWrite)
            {
                queryResult.SystemErrorCode = SystemErrorCode.InvalidParameter;

                return null;
            }

            int startAfterLayerIndex = (startAfterLayer != null ? (int)startAfterLayer.Order : -1);
            VOIQueryResult queryResult1;
            bool parentFound = false;

            LayerBase? derivationContentLayer = null, derivationTargetLayer = null;
            LayerIDOContext? derivationTargetLayerContext = null;
            bool targetWithAccessCompatibilityErrorFound = false;
            uint derivationSourceContentDepth = 0, derivationLayerAvailableDepth = 0;

            foreach (var layerContext in m_Layers)
            {
                // TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                if (layerContext.Layer.Order <= startAfterLayerIndex)
                {
                    continue;
                }

                // Try to obtain compatible volume object info
                CanonicObjectPathElement layerPath = path.GetSubPath(currentDepth);

                // Try finding existing entry first
                IVolumeObjectInfo objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags | VoAccessFlags.GenericWrite, shareMode, VoCreationDispositionX.TruncateExisting, options, false, out queryResult1, Depth);
                
                if (objectInfo != null)
                {
                    if (queryResult1.IsDeleted == true)
                    {
                        Debug.Assert(false, "TODO: Deleted objects should yield flag and not an object");

                        // FSO is actually deleted object -> no point in going deeper.
                        // I can create the file in second pass aparently.

                        // If there's a layer which can house the FSO, it shall be found in second ("create") pass
                        derivationContentLayer = layerContext.Layer;
                        // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                        // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.

                        break;
                    }

                    // Object info is valid and is not deleted -> this is the outright response to the query

                    // Using existing file for response -> yield proper result
                    queryResult.SystemErrorCode = SystemErrorCode.Success;

                    return objectInfo.GetCompatibleAccessor(context);
                }

                if (queryResult1.IsDeleted == true)
                {
                    // FSO is actually deleted object -> no point in going deeper.
                    // I can create the file in second pass aparently.

                    // If there's a layer which can house the FSO, it shall be found in second ("create") pass
                    derivationContentLayer = layerContext.Layer;
                    // TODO: does this make sense at all here? How can I get to a point where I could use this one for any operation where the higher-tier construct would be derivable from ^? Probably none.

                    // TODO: The only point to resolve here now is whether to yield "path" or "file" absence.

                    break;
                }

                // VOI is not valid, meaning it either isn't supported or request is not compatible
                if (queryResult1.PathError == true)
                {
                    // VOI is not in the layer
                    parentFound |= queryResult1.ParentFound;

                    // If this layer is writeable, it can be used to house derived object
                    if ((derivationTargetLayer == null) && (layerContext.Layer.IsWriteable) && (ApiHelpers.IsWriteAccess(accessFlags, options)))
                    {
                        derivationTargetLayerContext = layerContext;
                        derivationTargetLayer = layerContext.Layer;
                        derivationLayerAvailableDepth = queryResult1.Depth;
                    }
                }
                else if (queryResult1.AccessUnsupportedOnLayer)
                {
                    // VOI exists but cannot be acquired due to access compatibility - this layer can be used as a source though
                    // TODO: Assert/fail on source existing already
                    derivationContentLayer = layerContext.Layer;
                    targetWithAccessCompatibilityErrorFound = true;
                    derivationSourceContentDepth = queryResult1.Depth;

                    break;
                }
                else
                {
                    // It's just incompatible or such
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return null;
                }
            }

            // File is not there or is not writeable on its current layer -> lock parent folder and clone if needed/...
            //VOAQueryResult queryResultParentDir = new();
            //CanonicObjectPath parentPath = path.GetParentPath2();
            //IVolumeObjectAccessor? parentDirectory = m_Root.GetVolumeObjectAccessor(context, parentPath, VoAccessFlags.Synchronize, VoShareModeX.Read | VoShareModeX.Write, VoCreationDispositionX.OpenExisting, VoAccessorOptions.OpenDirectory, startAfterLayer, ref queryResultParentDir);

            //if (parentDirectory == null)
            //{
            //    // Parent is not available -> stop the effort
            //    queryResult.SystemErrorCode = SystemErrorCode.PathNotFound;

            //    return null;
            //}

            // Parent is now present and guarded against deletion





            // If the VOI could not be created due to compatibility issue it is possible it can be cloned to writeable backend layer and opened -> try
            if (targetWithAccessCompatibilityErrorFound)
            {
                // May attempt to clone if there's "where"
                Debug.Assert(derivationContentLayer != null);

                if (derivationTargetLayer == null)
                {
                    // No suitable cloning target found, abort with access error
                    queryResult.SystemErrorCode = SystemErrorCode.AccessDenied;

                    return null;
                }

                Debug.Assert((context.HLockLevel.Mode == LockMode.Write && context.HLockLevel.Depth <= derivationLayerAvailableDepth) ||
                    (context.HLockLevel.Depth == derivationSourceContentDepth && context.HLockLevel.Mode == LockMode.Read));

                // Per ^ I now own a read lock to the object in question, and read locks to all its ancestors. 
                if ((context.HLockLevel.Mode != LockMode.Write || context.HLockLevel.Depth > derivationLayerAvailableDepth))
                {
                    upgradeLock = true;
                    lockUpgradeDepth = derivationLayerAvailableDepth;

                    return null;
                }

                // Hierarchy locks: here I have write lock to entire path hierarchy all the way down to last object in writeable layer which I was able to find last time around. The object is guaranteed to exist since I own read lock to its parent target object all the time. Owning the write lock means I can instantiate anything on the path here. At the same time I possibly did find all objects to derive from already, might have remembered those...
                bool instantiateResult = derivationTargetLayer.InstantiateFromSource(context, path, derivationContentLayer, Depth);

                // TODO: This is wrong, instantiation can fail!
                // TODO: Why/how can it fail? What do I do if it does?
                Debug.Assert(instantiateResult);

                // At this point the only thing which can happen is that other request creates/created the instance in parallel/ahead. Since this request owns read locks for the hierarchy the "other" request would only produce the same outcome in the same target layer -> I don't need to worry about looking through the full layer stack again, going into target layer is enough.
                // ^ This is bullshit in this context with HLocks. This request owns write HLocks here so there cannot be any "concurrent success" here.
                // At the same time it's right to assume I only need to look within this current layer when instantiation was done, since this layer is the only place where target content can be.


                // Try to obtain compatible volume object info
                CanonicObjectPathElement layerPath = path.GetSubPath((uint)((int)currentDepth - derivationTargetLayerContext!.SinkDepth));


                IVolumeObjectInfo objectInfo = derivationTargetLayer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.TruncateExisting, options, false, out queryResult1, Depth);

                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                // Evaluate status information returned by the ^ and determine whether I can
                // - ask for handle directly
                // - request instantiation to "this" layer
                // - request instantiation from "this" layer
                // - reject the request outright
                if (objectInfo != null)
                {
                    Debug.Assert(queryResult1.IsDeleted == false, "This should not be possible per hierarchy locks");

                    // Object info is valid and is not deleted -> this is the outright response to the query, use it to create accessor. This call is expected to succeed since the TryGet did.
                    // TODO: a) it sucks to re-state the intent here - all the params etc.
                    //       b) for sake of concurrent access to the VOI the lock should not be exclusive -> VOI should remember contexts of pending "locks"
                    //       c) "Unlock" is needed here, perhaps using some armed -> fire policy


                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;
                    //queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return objectInfo.GetCompatibleAccessor(context);
                }

                Debug.Assert(queryResult1.PathError == false, "This should not be possible per hierarchy locks");

                // It's just incompatible or such
                queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                return null;
            }

            // TODO: Cloning!


            // Cloning not possible/performed -> no luck. Yield error result per information available from above - either parent or target not found


            // Go through layers again and do "open always" this time. First pass did not find existing file, parent directory is now defined. The assumption is the only operation to consider would be another concurrent IO on the same file, but that would need to happen on the first writeable layer here -> this call would encounter the same FSO on the same layer now.
            foreach (var layerContext in m_Layers)
            {
                // TODO: Push layer order to context & keep it even for "ctx for backing lower-level layers"
                if (layerContext.Layer.Order <= startAfterLayerIndex)
                {
                    continue;
                }

                // Try to obtain compatible volume object info
                CanonicObjectPathElement layerPath = path.GetSubPath(currentDepth);

                // TODO: I don't like the "create directories on path" here. It smells.

                IVolumeObjectInfo objectInfo = layerContext.Layer.TryGetVolumeObjectInfo(context, layerPath, accessFlags, shareMode, VoCreationDispositionX.TruncateExisting, options, true, out queryResult1, Depth);

                // TODO: Lifetime? of the VOI (lock count)
                // TODO: Mechanism of info provision ("status") assuming the VOI is actual underlying object itself? Out struct?

                //// Evaluate status information returned by the ^ and determine whether I can
                //// - ask for handle directly
                //// - request instantiation to "this" layer
                //// - request instantiation from "this" layer
                //// - reject the request outright
                //if (objectInfo != null)
                //{
                //    // !!! TODO: Re-structure to avoid having to deal with this on multiple places
                //    parentDirectory.Release(context);
                //    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                //    return objectInfo.GetCompatibleAccessor(context);
                //}

                //// If the object exists and just fails the request this has to be the end of it
                //if (queryResult1.ObjectFound == true)
                //{
                //    parentDirectory.Release(context);
                //    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                //    return null;
                //}

                if (objectInfo != null)
                {
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return objectInfo.GetCompatibleAccessor(context);
                }

                if (queryResult1.ObjectFound == true)
                {
                    queryResult.SystemErrorCode = queryResult1.SystemErrorCode;

                    return null;
                }
            }

            queryResult.SystemErrorCode = parentFound ? SystemErrorCode.FileNotFound : SystemErrorCode.PathNotFound;

            // !!! TODO: Re-structure to avoid having to deal with this on multiple places
            //parentDirectory.Release(context);

            return null;
        }

        internal void EnsurePath(CanonicObjectPath? path)
        {
            if (path == null)
            {
                return;
            }

            EnsurePath(path.Root);
        }

        internal void EnsurePath(CanonicObjectPathElement element)
        {
            if (element == null)
            {
                return;
            }

            if (m_Children == null)
            {
                m_Children = new Dictionary<CanonicObjectName, InfrastructureDirectoryObject>();
            }

            if (m_Children.TryGetValue(element.Content, out var childIDO) == false)
            {
                m_Children[element.Content] = childIDO = new InfrastructureDirectoryObject(m_Volume, this, element.Content);
            }

            childIDO.EnsurePath(element.Next);
        }

        internal void InsertLayer(LayerBase layer)
        {
            InsertLayer(layer.Path?.Root, 0, layer);
        }

        private void InsertLayer(CanonicObjectPathElement? element, uint depth, LayerBase layer)
        {
            if (m_Layers == null)
            {
                m_Layers = new List<LayerIDOContext>();
            }

            // TODO Check the math here - does this support negative SinkDepth?
            m_Layers.Add(new LayerIDOContext(layer, (int)(depth - layer.Depth)));

            if (element != null)
            {
                m_Children[element.Content].InsertLayer(element.Next, depth + 1, layer);
            }
            else
            {
                if (m_Children != null)
                {
                    foreach (var child in m_Children)
                    {
                        child.Value.InstallLayer(depth + 1, layer);
                    }
                }
            }
        }

        private void InstallLayer(uint depth, LayerBase layer)
        {
            if (m_Layers == null)
            {
                m_Layers = new List<LayerIDOContext>();
            }

            // TODO Check the math here - does this support negative SinkDepth?
            m_Layers.Add(new LayerIDOContext(layer, (int)(depth - layer.Depth)));

            if (m_Children != null)
            {
                foreach (var child in m_Children)
                {
                    child.Value.InstallLayer(depth + 1, layer);
                }
            }
        }

        internal void CommitStructure()
        {
            if (m_Children != null)
            {
                foreach (var child in m_Children)
                {
                    child.Value.CommitStructure();
                }
            }

            if (m_Layers != null)
            {
                m_Layers = m_Layers.OrderBy(context => context.Layer.Order).ToList();
            }
        }
        internal CanonicObjectPath? GetSessionPath(IoRequestContext context)
        {
            CanonicObjectPathBuilder builder = new();

            AppendToPath(context, ref builder);

            var path = builder.ToCanonicObjectPath();

            return path;
        }

        protected void AppendToPath(IoRequestContext context, ref CanonicObjectPathBuilder builder)
        {
            if (m_Parent != null)
            {
                m_Parent.AppendToPath(context, ref builder);
                builder.Append(context, Name);
            }
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            creationTime = lastAccessTime = lastWriteTime = m_Volume.CreationTime;

            return SystemErrorCode.Success;
        }

        internal void EnumerateIdoForPath(IoRequestContext context, CanonicObjectPathElement? path, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos)
        {
            if (path == null)
            {
                foreach (var child in m_Children)
                {
                    infos[child.Key] = child.Value.GetEnumInfo(context);
                }

                return;
            }

            if (m_Children.TryGetValue(path.Content, out InfrastructureDirectoryObject? value) == false)
            {
#warning TODO: This has to be an error
                return;
            }

            value.EnumerateIdoForPath(context, path.Next, infos);
        }

#warning TODO: This should eventually implement some sort of directory/VO-specific interface.
#warning TODO: Resolve layer handling wrt. updates. For now the point is to work on general operation, not on update states.
    }
}
