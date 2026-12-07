using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Xml.Linq;
using System.Xml.Serialization;

using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Core.Stores;
using WW.VV.Layers.Local.Storage;

namespace WW.VV.Layers.Local
{
    internal class DirectoryNode : ChildNode
    {
        // TODO: Child names should be `ObjectName`, not the `Canonic` one? Maybe I'm just misusing it to get to original path easily?
        private Dictionary<CanonicObjectName, ChildNode>? m_Children;

        public override ulong EffectiveID => m_InstantiatedSourceAccessor?.ObjectID ?? m_ObjectID;

        public DirectoryNode(Layer layer, ulong id):
            base(layer, null, CanonicObjectName.Empty)
        {
            m_ObjectID = id;
            Name = layer.TryGetMountPathName();

            m_CreationTime = m_LastAccessTime = m_LastWriteTime = DateTime.Now.ToUniversalTime();
        }
        public DirectoryNode(Layer layer, DirectoryNode parent, CanonicObjectName name) :
            base(layer, parent, name)
        {
            // TODO: This needs better semantics: the ID should be layer-private
            m_ObjectID = layer.Volume.GetObjectID();

            m_CreationTime = m_LastAccessTime = m_LastWriteTime = DateTime.Now.ToUniversalTime();
        }

        /// <summary>
        /// Lock for exclusive access to DO's dynamic members.
        /// </summary>
        // TODO: Maybe replace this with parent type's lock object if it makes sense.
        private readonly object m_ContentLockObject = new();

        protected object GetContentLockObject() => m_ContentLockObject;

        internal IVolumeObjectInfo? TryGetAccessor(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, bool allowPathCreation, out VOIQueryResult queryResult, uint depth)
        {
            return TryGetAccessorInternal(context, layerPath, accessFlags, shareMode, disposition, options, allowPathCreation, out queryResult, depth);
        }

        protected IVolumeObjectInfo? TryGetAccessorInternal(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, bool creatingPathIfAbsent, out VOIQueryResult queryResult, uint depth)
        {
            // I should never be entering this without a lock for this level (or lower)
            Debug.Assert(context.HLockLevel.Depth >= depth || context.HLockLevel.Mode == LockMode.Write, "Hieararchy lock expected: either any lock covering current level, or write lock covering higher level");

            queryResult = new VOIQueryResult();

            if (layerPath == null)
            {
                return TryPreCreateHandle(context, CanonicObjectName.Empty, accessFlags, shareMode, disposition, options, out queryResult, depth);
            }

            var currentObjectName = layerPath.Content;
            var nextPathElement = layerPath.Next;

            ChildNode child0 = null;
            bool childFound = false;
            bool leafLevel = (nextPathElement == null);
            bool creatingObjectIfAbsent = CreatingEntry(disposition);

            // Need this to access actual map; I own at least the "read" lock for the structure here so it is safe to assume content cannot change.
            lock (GetContentLockObject())
            {
                if (m_Children == null)
                {
                    // Need to create children if I'm creating something
                    if ((creatingPathIfAbsent) || (leafLevel && creatingObjectIfAbsent))
                    {
                        // Looking for immediate child or "can create path" -> children are needed
                        m_Children = new Dictionary<CanonicObjectName, ChildNode>();
                    }
                    else
                    {
                        // I cannot proceed here -> yield "nothing here"
                        // No such child -> no luck
                        queryResult = new VOIQueryResult
                        {
                            PathError = true,
                            ParentFound = (layerPath.Next == null)
                        };

                        return null;
                    }
                }

                childFound = m_Children.TryGetValue(currentObjectName, out child0);
            }

            if (childFound == false)
            {
                // Child does not exist locally. If this object is derived from something or if ancestor levels are redirected, there can be an entry available "elsewhere" though
                // TODO: clarify redirection on ancestors

                //...

                // Assume no child
                if (leafLevel)
                {
                    if (creatingObjectIfAbsent)
                    {
                        // Check lock & either request or create
                        return HandleLeafObjectCreation(context, currentObjectName, layerPath, accessFlags, shareMode, disposition, options, out queryResult, depth);
                    }
                    else
                    {
                        // Child not found -> fail
                        return HandleLeafObjectAbsence(context, currentObjectName, layerPath, accessFlags, shareMode, disposition, options, out queryResult);
                    }
                }
                else
                {
                    if (creatingObjectIfAbsent == false)
                    {
                        // Child not found -> fail
                        return HandleAncestralObjectAbsence(context, currentObjectName, layerPath, accessFlags, shareMode, disposition, options, out queryResult);
                    }
                    else if (creatingPathIfAbsent)
                    {
                        // Creating child and path creation is supported -> check lock & either request or create
                        if ((context.HLockLevel.Mode != LockMode.Write || context.HLockLevel.Depth > Depth))
                        {
                            // Need to upgrade the lock and retry
                            queryResult.UpgradeLock = true;
                            queryResult.UpgradeLockDepth = Depth;

                            return null;
                        }

                        lock (GetContentLockObject())
                        {
                            child0 = new DirectoryNode(m_Layer, this, currentObjectName.Clone());
                            m_Children[child0.Name] = child0;
                        }

                        child0.RegisterForSerialization(context);
                    }
                    else 
                    {
                        // Path not found -> fail
                        throw new NotImplementedException();
                    }
                }
            }

            // Else the child is there -> either use it or descend, per type/depth
            if (layerPath.Next == null)
            {
                // It has to be the target
                return child0.TryPreCreateHandle(context, currentObjectName.Clone(), accessFlags, shareMode, disposition, options, out queryResult, depth);
            }

            // Else the child has to be a directory
            if (child0 is DirectoryNode node)
            {
                bool pushedLock = false;

                if (context.HLockLevel.Depth == depth && context.HLockLevel.Mode == LockMode.Read)
                {
                    context.LockHierarchySubNode(child0.Name, LockMode.Read);
                    pushedLock = true;
                }

                try
                {
                    return node.TryGetAccessorInternal(context, layerPath.Next, accessFlags, shareMode, disposition, options, creatingPathIfAbsent, out queryResult, depth + 1);
                }
                finally
                {
                    if (pushedLock)
                    {
                        context.PopHLock(context);
                    }
                }
            }

            // Mismatch - expected deeper path and found a file
            // TODO: Support alternate file streams in here?
            // TODO: Proper error status?
            queryResult = new VOIQueryResult
            {
                PathError = true,
                ParentFound = (layerPath.Next == null)
            };

            return null;
        }

        internal void Deserialize(IoRequestContext context, DirectoryManifest descriptor, Dictionary<ulong, Dictionary<ulong, ObjectInitContext>> updates, ref ulong maxID)
        {
            // This assumes "self" is loaded already
            ulong key = m_ObjectID;

            if (key > maxID)
            {
                maxID = key;
            }

            if (updates.TryGetValue(key, out var nodeUpdates))
            {
                updates.Remove(key);
            }

            HashSet<ulong> idsSeen = new();

            // Load stuff per descriptor
            if (descriptor != null)
            {
                if (descriptor.Files != null)
                {
                    foreach (var entry in descriptor.Files)
                    {
                        UpdateMaxId(ref maxID, entry.FileID);

                        idsSeen.Add(entry.FileID);

                        ObjectInitContext objectInitContext = null;

                        nodeUpdates?.TryGetValue(entry.FileID, out objectInitContext);

                        if (objectInitContext?.IsDeleted == true)
                        {
                            continue;
                        }

                        FileNode node = new FileNode(m_Layer, this, m_Layer.Volume.ObjectNameProvider.GetCanonicName(entry.Name));
                        FileDescriptor desc = objectInitContext?.Descriptor as FileDescriptor ?? entry;

                        node.InitializeFromDescriptor(context, desc);

                        AddChild(node);
                    }
                }

                if (descriptor.Dirs != null)
                {
                    foreach (var entry in descriptor.Dirs)
                    {
                        UpdateMaxId(ref maxID, entry.Self.FileID);
                        idsSeen.Add(entry.Self.FileID);

                        ObjectInitContext? objectInitContext = null;

                        nodeUpdates?.TryGetValue(entry.Self.FileID, out objectInitContext);

                        if (objectInitContext?.IsDeleted == true)
                        {
                            DeleteUpdatesRecursively(entry, updates);

                            continue;
                        }

                        DirectoryNode node = new DirectoryNode(m_Layer, this, m_Layer.Volume.ObjectNameProvider.GetCanonicName(entry.Self.Name));
                        DirectoryDescriptor desc = objectInitContext?.Descriptor as DirectoryDescriptor ?? entry.Self;

                        node.InitializeFromDescriptor(context, desc);

                        AddChild(node);

                        // Load node's subs
                        node.Deserialize(context, entry, updates, ref maxID);
                    }
                }
            }

            // Process any entries from 'nodeUpdates' not covered in load so far
            if (nodeUpdates != null)
            {
                foreach (var entry in nodeUpdates)
                {
                    UpdateMaxId(ref maxID, entry.Key);

                    if (idsSeen.Contains(entry.Key))
                    {
                        continue;
                    }

                    if (entry.Value.IsAddedOrUpdated == false)
                    {
                        // This branch is possible when a file is added and deleted in single frame, frames currently don't record
                        // "newly added" so such an action may result in just "delete" record.
                        Debug.Assert(entry.Value.IsDeleted);

                        continue;
                    }

                    if (entry.Value.Descriptor is FileDescriptor fileDesc)
                    {
                        // Adding new file
                        FileNode node = new FileNode(m_Layer, this, m_Layer.Volume.ObjectNameProvider.GetCanonicName(fileDesc.Name));

                        node.InitializeFromDescriptor(context, fileDesc);

                        AddChild(node);
                    }
                    else if (entry.Value.Descriptor is DirectoryDescriptor dirDesc)
                    {
                        // Adding new dir
                        DirectoryNode node = new DirectoryNode(m_Layer, this, m_Layer.Volume.ObjectNameProvider.GetCanonicName(dirDesc.Name));

                        node.InitializeFromDescriptor(context, dirDesc);

                        AddChild(node);

                        // Load node's subs
                        node.Deserialize(context, null, updates, ref maxID);
                    }
                    else
                    {
                        Debug.Assert(false);
                    }
                }
            }
        }

        /// <summary>
        /// Removes updates for this entry and its sub-nodes as this node is being deleted.
        /// </summary>
        private void DeleteUpdatesRecursively(DirectoryManifest entry, Dictionary<ulong, Dictionary<ulong, ObjectInitContext>> updates)
        {
            if (entry.Dirs != null)
            {
                foreach (var dir in entry.Dirs)
                {
                    DeleteUpdatesRecursively(dir, updates);
                }
            }

            updates.Remove(entry.Self.FileID);
        }

        private static void UpdateMaxId(ref ulong maxID, ulong id)
        {
            if (id > maxID)
            {
                maxID = id;
            }
        }

        //[NotThreadSafe]
        private void AddChild(ChildNode node)
        {
            if (m_Children == null)
            {
                m_Children = new();
            }

            m_Children[node.Name] = node;
        }

        private static IVolumeObjectInfo? HandleAncestralObjectAbsence(IoRequestContext context, CanonicObjectName currentObjectName, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult)
        {
            // Parent does not exist, leaf does not exist when expected
            queryResult = new VOIQueryResult
            {
                PathError = true,
                ParentFound = false
            };

            return null;
        }

        private static IVolumeObjectInfo? HandleLeafObjectAbsence(IoRequestContext context, CanonicObjectName currentObjectName, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult)
        {
            // Parent exist, leaf does not when expected
            queryResult = new VOIQueryResult
            {
                PathError = true,
                ParentFound = true
            };

            return null;
        }

        private IVolumeObjectInfo? HandleLeafObjectCreation(IoRequestContext context, CanonicObjectName currentObjectName, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult, uint depth)
        {
            // I'm creating leaf-level object. I own write lock on parent and I know the target does not exist (TODO: here? or anywhere?).
            if ((options & VoAccessorOptions.OpenDirectory) == VoAccessorOptions.OpenDirectory)
            {
                // I'm creating a directory
                DirectoryNode child = new(m_Layer, this, currentObjectName.Clone());

                lock (GetContentLockObject())
                {
                    m_Children[child.Name] = child;
                }

                child.RegisterForSerialization(context);

                // Use "Open existing" disposition now - not creating anymore, I just did that.
                return child.TryPreCreateHandle(context, currentObjectName.Clone(), accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, out queryResult, depth);
            }
            else
            {
                // I'm creating a file
                FileNode child = new(m_Layer, this, currentObjectName.Clone());

                lock (GetContentLockObject())
                {
                    m_Children[child.Name] = child;
                }

                child.RegisterForSerialization(context);

                // Use "Open existing" disposition now - not creating anymore, I just did that.
                return child.TryPreCreateHandle(context, currentObjectName.Clone(), accessFlags, shareMode, VoCreationDispositionX.OpenExisting, options, out queryResult, depth);
            }
        }

        private static bool CreatingEntry(VoCreationDispositionX disposition)
        {
            return ((disposition == VoCreationDispositionX.CreateNew) || (disposition == VoCreationDispositionX.CreateAlways) || (disposition == VoCreationDispositionX.OpenAlways));
        }

        internal bool EnsureDerivedFileSystemObject(IoRequestContext context, CanonicObjectPath path, LayerBase sourceLayer, uint depth)
        {
            return EnsureDerivedFileSystemInternal(context, path?.Root, sourceLayer, depth);
        }
        private bool EnsureDerivedFileSystemInternal(IoRequestContext context, CanonicObjectPathElement path, LayerBase sourceLayer, uint depth)
        {
            CanonicObjectName currentObjectName = path.Content;
            var nextPathElement = path.Next;

            ChildNode child0 = null;
            bool childFound = false;
            //bool leafLevel = (nextPathElement == null);

            // Need this to access actual map; I own at least the "read" lock for the structure here so it is safe to assume content cannot change.
            lock (GetContentLockObject())
            {
                if (m_Children == null)
                {
                    // Need to create children if I'm creating something
                    m_Children = new Dictionary<CanonicObjectName, ChildNode>();
                }
                else
                {
                    childFound = m_Children.TryGetValue(currentObjectName, out child0);
                }
            }

            // Hierarchy locks: this shall only be invoked with a write lock on a level which may be missing the child.
            Debug.Assert(((context.HLockLevel.Mode == LockMode.Read) && (context.HLockLevel.Depth > depth) && childFound) || ((context.HLockLevel.Mode == LockMode.Write) && (context.HLockLevel.Depth <= depth)));

            if (childFound == false)
            {
                // Child does not exist locally. If this object is derived from something or if ancestor levels are redirected, there can be an entry available "elsewhere" though

                // TODO: Figure out which entry to use as content source; potentially use result from the operation "so far" (since search for source had to pass intermediate sources)
                CanonicObjectPath childPath = ComputeSubObjectVolumePath(context, currentObjectName);

                // TODO: Verify this works for directories!!
                VOAQueryResult res1 = new();

                IVolumeObjectAccessor? childAccessor = m_Layer.Volume.GetVolumeObjectAccessor(context, childPath, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res1);

                if (childAccessor == null)
                {
                    // Fail - share or else? Abort!
                    return false;
                }

                if (childAccessor.IsDirectory)
                {
                    DirectoryNode childDir = new(m_Layer, this, currentObjectName.Clone());

                    childDir.ConfigureInstantiationSource(context, childAccessor);
                    child0 = childDir;
                }
                else
                {
                    FileNode childFile = new(m_Layer, this, currentObjectName.Clone());

                    childFile.ConfigureInstantiationSource(context, childAccessor);
                    child0 = childFile;
                }

                m_Children[child0.Name] = child0;

                child0.RegisterForSerialization(context);
            }

            // I have the child now
            if (nextPathElement == null)
            {
                // No more sub-objects to ensure, I instantiated what I wanted
                //child0.OnInstantiated();

                return true;
            }

            // Else the child has to be a directory
            Debug.Assert(child0 is DirectoryNode, "Expecting child directory since instantiation is only expected to be invoked after specific sequence of objects has already been seen.");

            if (child0 is DirectoryNode node)
            {
                return node.EnsureDerivedFileSystemInternal(context, nextPathElement, sourceLayer, depth + 1);
            }

            throw new InvalidOperationException();
        }

        private void ConfigureInstantiationSource(IoRequestContext context, IVolumeObjectAccessor childAccessor)
        {
            // TODO: Should I keep a handle to the child here?
            m_InstantiatedSourceAccessor = new RuntimeDirectoryInstantiationSource(this, childAccessor, childAccessor.Layer);

            //m_HasExplicitAttributes = false;

            SystemErrorCode result = childAccessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, context);

            if (result == SystemErrorCode.Success)
            {
                m_CreationTime = creationTime;
                m_LastAccessTime = lastAccessTime;
                m_LastWriteTime = lastWriteTime;
            }

            // TODO: Make sure this one gets released when the file gets deleted
            // TODO: "this" needs to be notified when target changes/is removed/...
        }

        private RuntimeDirectoryInstantiationSource? m_InstantiatedSourceAccessor;

        private CanonicObjectPath ComputeSubObjectVolumePath(IoRequestContext context, CanonicObjectName subObjectName)
        {
            // TODO: Optimize using builder
            CanonicObjectPath? path = GetSessionPath();

            return CanonicObjectPath.Append(path, subObjectName);
        }

        protected override void FillAttributesInternal(IoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            base.FillAttributesInternal(ioRequestContext, ref attributes);

            attributes.Attributes = m_FileAttributes;
            attributes.FileSize = 0;
            attributes.AllocationSize = 0;

            if (m_InstantiatedSourceAccessor != null)
            {
                VolumeObjectAllInformation info = new();

                // TODO Error code!
                m_InstantiatedSourceAccessor.GetAttributes(ref info, ioRequestContext);
                attributes.Id = info.Id;
            }

            attributes.SecurityAttributes = m_SecurityAttributes;
        }

        internal override SystemErrorCode GetAttributes(IoRequestContext context, out FileAttributes attributes)
        {
            attributes = (FileAttributes) m_FileAttributes;

            return SystemErrorCode.Success;
        }


        internal void GetEntriesByPathIntern(IoRequestContext ioRequestContext, CanonicObjectPathElement path, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos)
        {
            if (path != null)
            {
                DirectoryNode childDir;

                lock (m_ContentLockObject)
                {
                    if ((m_Children == null) || (m_Children.TryGetValue(path.Content, out var child) == false))
                    {
                        return;
                    }

                    childDir = child as DirectoryNode;
                }

                if (childDir == null)
                {
                    return;
                }

                childDir.GetEntriesByPathIntern(ioRequestContext, path.Next, infos);

                return;
            }

            // This is the place!
            if (m_Children != null)
            {
                foreach (var child in m_Children)
                {
                    if (infos.ContainsKey(child.Key))
                    {
                        continue;
                    }

                    // Add entry for said child
                    infos[child.Key] = child.Value.GetEnumInfo(ioRequestContext);
                }
            }

            // Add special entries
            if (infos.ContainsKey(m_Layer.Volume.CurrentFolderMetaName) == false)
            {
                var ei = GetEnumInfo(ioRequestContext);

                ei.Name = m_Layer.Volume.CurrentFolderMetaName.Original.Name;

                infos[m_Layer.Volume.CurrentFolderMetaName] = ei;
            }

            if (infos.ContainsKey(m_Layer.Volume.ParentFolderMetaName) == false)
            {
                if (m_Parent != null)
                {
                    var ei = m_Parent.GetEnumInfo(ioRequestContext);

                    ei.Name = m_Layer.Volume.ParentFolderMetaName.Original.Name;

                    infos[m_Layer.Volume.ParentFolderMetaName] = ei;
                }
                else
                {
                    var ei = GetEnumInfo(ioRequestContext);

                    ei.Name = m_Layer.Volume.ParentFolderMetaName.Original.Name;

                    infos[m_Layer.Volume.ParentFolderMetaName] = ei;
                }
            }
        }

        internal override VolumeObjectEnumInfo GetEnumInfo(IoRequestContext context)
        {
            ulong objectId = m_ObjectID;

            if (m_InstantiatedSourceAccessor != null)
            {
                VolumeObjectAllInformation info = new();

                // TODO Error code!
                m_InstantiatedSourceAccessor.GetAttributes(ref info, context);
                objectId = info.Id;

            }

            return new VolumeObjectEnumInfo()
            {
                Attributes = m_FileAttributes,
                Size = 0,
                Name = Name?.Original.Name ?? String.Empty,
                CreationTime = m_CreationTime,
                LastAccessTime = m_LastAccessTime,
                LastWriteTime = m_LastWriteTime,
                IsDeleted = IsDeleted,
                DbgObject = this,
                SecurityAttributes = m_SecurityAttributes,
                Id = objectId,
                Object = this
            };
        }

        internal SystemErrorCode Move(IoRequestContext ioRequestContext, HandleWrapper accessor, CanonicObjectPath targetPath)
        {
            // The move requires write lock on common ancestor of both start and target location -> I need to go from above
            return m_Layer.Volume.MoveDirectory(ioRequestContext, m_Layer, accessor, targetPath);
        }

        internal SystemErrorCode MoveFileWithHLs(IoRequestContext ioRequestContext, IVolumeObjectAccessor sourceAccessor, bool replaceIfExists, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot, uint depth)
        {
            if ((ioRequestContext.HLocks.Peek().Mode == LockMode.Read) && (ioRequestContext.HLocks.Count < depth))
            {
                LockMode lockMode = (sourcePathPivot.Content.Equals(targetPathPivot.Content) ? LockMode.Read : LockMode.Write);

                ioRequestContext.LockHierarchySubNode(Name, lockMode);
            }

            if (sourcePathPivot.Content.Equals(targetPathPivot.Content))
            {
                if (sourcePathPivot.Next != null)
                {
                    if (targetPathPivot.Next == null)
                    {
                        // TODO: Verify what is being returned in Windows & Posix
                        return SystemErrorCode.InvalidParameter;
                    }

                    // Go down
                    return (m_Children[sourcePathPivot.Content] as DirectoryNode).MoveFileWithHLs(ioRequestContext, sourceAccessor, replaceIfExists, sourcePathPivot.Next, targetPathPivot.Next, depth + 1);
                }

                // I arrived at the file node itself. The only legit case when this can be supported is when changing case in-place
                if (targetPathPivot.Next != null)
                {
                    // TODO: Verify what is being returned in Windows & Posix
                    return SystemErrorCode.InvalidParameter;
                }

                // Just replace the name
                m_Children[sourcePathPivot.Content].UpdateName(ioRequestContext, targetPathPivot.Content);

                return SystemErrorCode.Success;
            }

            // Names differ, I should have write lock for this level
            Debug.Assert(ioRequestContext.HLocks.Peek().Mode == LockMode.Write);

            return MoveFileWithinTree(ioRequestContext, sourceAccessor, replaceIfExists, sourcePathPivot, targetPathPivot);
        }
        internal SystemErrorCode MoveDirectoryWithHLs(IoRequestContext ioRequestContext, IVolumeObjectAccessor sourceAccessor, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot, uint depth)
        {
            if ((ioRequestContext.HLocks.Peek().Mode == LockMode.Read) && (ioRequestContext.HLocks.Count < depth))
            {
                LockMode lockMode = (sourcePathPivot.Content.Equals(targetPathPivot.Content) ? LockMode.Read : LockMode.Write);

                ioRequestContext.LockHierarchySubNode(Name, lockMode);
            }

            if (sourcePathPivot.Content.Equals(targetPathPivot.Content))
            {
                Debug.Assert(sourcePathPivot.Next != null);
                Debug.Assert(targetPathPivot.Next != null);

                if ((m_Children == null) || (m_Children[sourcePathPivot.Content] is not DirectoryNode directoryNode))
                {
                    // Cannot move - treat as access issue
                    return SystemErrorCode.AccessDenied;
                }

                // Go down
                return directoryNode.MoveDirectoryWithHLs(ioRequestContext, sourceAccessor, sourcePathPivot.Next, targetPathPivot.Next, depth + 1);
            }

            // Names differ, I should have write lock for this level
            Debug.Assert(ioRequestContext.HLocks.Peek().Mode == LockMode.Write);

            return MoveDirectoryWithinTree(ioRequestContext, sourceAccessor, sourcePathPivot, targetPathPivot);
        }

        private SystemErrorCode MoveFileWithinTree(IoRequestContext ioRequestContext, IVolumeObjectAccessor sourceAccessor, bool replaceIfExists, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot)
        {
            // Get source object
            FileNode? source = (GetChildByPath(sourcePathPivot) as FileNode);

            if (source == null)
            {
                return SystemErrorCode.FileNotFound;
            }

            // Get full path to target and try to open it for delete
            CanonicObjectPath? selfSessionPath = GetSessionPath();
            CanonicObjectPath targetSessionPath = CanonicObjectPath.Append(selfSessionPath, targetPathPivot.Clone());

            VOAQueryResult res1 = new();
            IVolumeObjectAccessor? targetAccessor = m_Layer.Volume.GetVolumeObjectAccessor(ioRequestContext, targetSessionPath, replaceIfExists ? VoAccessFlags.Delete : VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, null, ref res1);

            if (targetAccessor != null)
            {
                // Target exists and I can delete/replace it if so desired
                try
                {
                    if (replaceIfExists == false)
                    {
                        return SystemErrorCode.AlreadyExists;
                    }

                    return source.ReplaceExistingEntry(ioRequestContext, targetAccessor);
                }
                finally
                {
                    targetAccessor.Release(ioRequestContext);
                }
            }
            else if (res1.SystemErrorCode == SystemErrorCode.PathNotFound)
            {
                // Target does not exist and its parent does not exist -> cannot move
                return SystemErrorCode.PathNotFound;
            }
            else if (res1.SystemErrorCode == SystemErrorCode.FileNotFound)
            {
                // Target does not exist and its parent does exist -> can move, cannot replace
                // if (replaceExisting)
                // {
                //      return SystemErrorCode.FileNotFound;
                // }

                // Get the parent directory and ensure it is writeable (= in local layer)
                CanonicObjectPath? targetParentSessionPath =  targetSessionPath.GetParentPath2(ioRequestContext.CanonicObjectNameCache);

                VOAQueryResult parentAccessRes1 = new();
                IVolumeObjectAccessor? targetParentAccessor = m_Layer.Volume.GetVolumeObjectAccessor(ioRequestContext, targetParentSessionPath, VoAccessFlags.WriteData, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.OpenDirectory, null, ref parentAccessRes1);

                if (targetParentAccessor == null)
                {
                    // Odd? It should exist in some layer but could not be instantiated or opened for writing?
                    return parentAccessRes1.SystemErrorCode;
                }

                try
                {
                    return source.MoveToNewEntry(ioRequestContext, targetParentAccessor, targetPathPivot);
                }
                finally
                {
                    targetParentAccessor.Release(ioRequestContext);
                }
            }
            else
            {
                // Target exists but accessor could not be obtained -> I cannot delete/replace it if so desired
                if (replaceIfExists == false)
                {
                    return SystemErrorCode.AlreadyExists;
                }

                return res1.SystemErrorCode;
            }
        }

        private SystemErrorCode MoveDirectoryWithinTree(IoRequestContext ioRequestContext, IVolumeObjectAccessor sourceAccessor, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot)
        {
            DirectoryNode source = (GetChildByPath(sourcePathPivot) as DirectoryNode)!;

            //CanonicObjectPath originalPath = sourceAccessor.Path;

            if (GetChildByPath(targetPathPivot) is DirectoryNode target)
            {
                // TODO: This should be outright failure probably, fix the exit code
                return SystemErrorCode.AlreadyExists;
                //return source.MoveToExistingEntry(ioRequestContext, target);
            }
            else
            {
                // Check whether the target exists on a sub-layer perhaps
                CanonicObjectPath targetSessionPath = GetSessionPath();
                var tmpClone = CanonicObjectPath.Clone(targetSessionPath);

                targetSessionPath = CanonicObjectPath.Append(targetSessionPath, targetPathPivot.Clone());

                CanonicObjectPath targetParentPath = targetSessionPath.GetParentPath2();
                uint cloneDepth = CanonicObjectPath.GetDepth(tmpClone);

                CanonicObjectPathElement? localParentPath = CanonicObjectPath.GetSubPath0(targetParentPath, cloneDepth);

                // Try inserting into parent
                if (GetChildByPath(localParentPath) is not DirectoryNode targetParent)
                {
                    return SystemErrorCode.PathNotFound;
                }

                VOAQueryResult res1 = new();
                IVolumeObjectAccessor? targetOtherAccessor = m_Layer.Volume.GetVolumeObjectAccessor(ioRequestContext, targetSessionPath, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res1);

                bool hasExistingTargetOnLowerLayer = (targetOtherAccessor != null);

                targetOtherAccessor?.Release(ioRequestContext);

                if (hasExistingTargetOnLowerLayer)
                {
                    // TODO: This has to deal with case when the target is marked as deleted, too!!!
                    return SystemErrorCode.AlreadyExists;
                }

                var sourceSessionPath = source.GetSessionPath();

                VOAQueryResult res2 = new();
                IVolumeObjectAccessor? sourceOtherAccessor = m_Layer.Volume.GetVolumeObjectAccessor(ioRequestContext, sourceSessionPath, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res2);

                bool hasExistingSourceOnLowerLayer = (sourceOtherAccessor != null);

                sourceOtherAccessor?.Release(ioRequestContext);

                return source.MoveToNewEntry(ioRequestContext, targetParent, targetPathPivot, hasExistingSourceOnLowerLayer);
            }
        }
        internal SystemErrorCode MoveToNewEntry(IoRequestContext ioRequestContext, DirectoryNode targetParent, CanonicObjectPathElement targetPathPivot, bool hasExistingSourceOnLowerLayer)
        {
            // Target entry does not exist, we just have its path

            // TODO: interpret "Replace" flag as well

            //if (hasExistingSourceOnLowerLayer && "replace" == false)
            //{
            // Fail: already exists   
            //}

            // Add the entry to the target parent dir
            CanonicObjectName name = targetPathPivot.GetSubPath(targetPathPivot.Depth - 1).Content.Clone();
            bool added = targetParent.AddChildOnMove(ioRequestContext, this, name);

            Debug.Assert(added);

            // Create stub in current parent if necessary (if it's overriding existing lower level entry)
            m_Parent.RemoveChildDirectoryOnMove(this, hasExistingSourceOnLowerLayer);

            // Rename & change parent here
            Name = name;
            m_Parent = targetParent;

            RegisterForSerialization(ioRequestContext);

            return SystemErrorCode.Success;
        }

        private ChildNode? GetChildByPath(CanonicObjectPathElement path)
        {
            if (path == null)
            {
                return this;
            }

            if (m_Children == null)
            {
                return null;
            }

            if (m_Children.TryGetValue(path.Content, out ChildNode? child) == false)
            {
                return null;
            }

            if (path.Next == null)
            {
                return child;
            }

            return (child as DirectoryNode).GetChildByPath(path.Next);
        }

        internal SystemErrorCode DeleteFile(IoRequestContext ioRequestContext, CanonicObjectPathElement pathPivot)
        {
            if (ioRequestContext.HLockLevel.Depth < Depth && ioRequestContext.HLockLevel.Mode == LockMode.Read)
            {
                // Need a lock
                // Get write lock if pivot references local file (= child of this directory)
                LockMode lockMode = ((pathPivot.Next != null) ? LockMode.Read : LockMode.Write);

                ioRequestContext.LockHierarchySubNode(Name, lockMode);
            }

            if (pathPivot.Next != null)
            {
                return (m_Children[pathPivot.Content] as DirectoryNode).DeleteFile(ioRequestContext, pathPivot.Next);
            }

            Debug.Assert(ioRequestContext.HLocks.Peek().Mode == LockMode.Write);
            
            var target = m_Children[pathPivot.Content];

            target.CommitDeletion(ioRequestContext);
            target.RegisterForSerialization(ioRequestContext);

            VOAQueryResult res1 = new();

            var subLayerObject = m_Layer.Volume.GetVolumeObjectAccessor(ioRequestContext, target.GetSessionPath(), VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res1);

            bool keepStub = (subLayerObject != null);

            subLayerObject?.Release(ioRequestContext);

            if (keepStub == false)
            {
                m_Children.Remove(pathPivot.Content);
                target.RegisterForRemoval(ioRequestContext);

                if (target.Flush(ioRequestContext) == false)
                {
                    // `Flush` does not do IO for deleted objects and should not fail
                    Layer.Volume.Logger.LogCritical("Failed to flush deleted file object at {Path}", target.GetSessionPath()?.ToPureString());
                }

                target.Dispose();
            }

            return SystemErrorCode.Success;
        }
        internal SystemErrorCode DeleteDirectory(IoRequestContext ioRequestContext, CanonicObjectPathElement pathPivot)
        {
            // Get write lock if pivot references local file (= child of this directory)
            LockMode lockMode = ((pathPivot.Next != null) ? LockMode.Read : LockMode.Write);

            if (ioRequestContext.HLockLevel.Depth < Depth)
            {
                ioRequestContext.LockHierarchyNode(m_Layer.Volume.RootLockContext, Name, lockMode);
            }

            if (pathPivot.Next != null)
            {
                return (m_Children[pathPivot.Content] as DirectoryNode).DeleteDirectory(ioRequestContext, pathPivot.Next);
            }

            Debug.Assert(ioRequestContext.HLocks.Peek().Mode == LockMode.Write);

            var target = m_Children[pathPivot.Content];

            Debug.Assert(target is DirectoryNode);
            Debug.Assert(((target as DirectoryNode).m_Children?.Count(c => c.Value.IsDeleted == false) ?? 0) == 0);

            target.CommitDeletion(ioRequestContext);
            target.RegisterForSerialization(ioRequestContext);

            VOAQueryResult res1 = new();

            var subLayerObject = m_Layer.Volume.GetVolumeObjectAccessor(ioRequestContext, target.GetSessionPath(), VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res1);

            bool keepStub = (subLayerObject != null);

            subLayerObject?.Release(ioRequestContext);

            if (keepStub == false)
            {
                m_Children.Remove(pathPivot.Content);
                target.RegisterForRemoval(ioRequestContext);

                if (target.Flush(ioRequestContext) == false)
                {
                    // `Flush` does not do IO for deleted objects and should not fail
                    Layer.Volume.Logger.LogCritical("Failed to flush deleted directory object at {Path}", target.GetSessionPath()?.ToPureString());
                }

                target.Dispose();
            }

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode TryMarkDirectoryForDeletion(IoRequestContext ioRequestContext, CanonicObjectPathElement pathPivot)
        {
            if (ioRequestContext.HLockLevel.Depth < Depth)
            {
                // Need a lock - just read, no structural changes here
                ioRequestContext.LockHierarchySubNode(Name, LockMode.Read);
            }

            if (pathPivot.Next != null)
            {
                if (m_Children?[pathPivot.Content] is not DirectoryNode directoryNode)
                {
                    return SystemErrorCode.AccessDenied;
                }

                return directoryNode.TryMarkDirectoryForDeletion(ioRequestContext, pathPivot.Next);
            }

            // I now own read locks for entire hierarchy all the way till current node -> no concurrent structural changes. Check there are any (undeleted) objects left

            var target = m_Children[pathPivot.Content];
            var layers = Layer.Volume.GetLayers();

            Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos = ioRequestContext.EnumInfos;

            for (uint index = Layer.Order; index < layers.Count; ++index)
            {
                var layer = layers[(int)index];

                // !! Do not include metas or use "better" check mode
                layer.GetEntriesByPath(ioRequestContext, target.GetSessionPath(), infos, out bool terminalNode);

                if (terminalNode)
                {
                    break;
                }
            }

            bool anyValidNonMeta = false;

            foreach (var info in infos)
            {
                if ((info.Key == m_Layer.Volume.CurrentFolderMetaName) || (info.Key == m_Layer.Volume.ParentFolderMetaName))
                {
                    continue;
                }

                if (info.Value.IsDeleted == false)
                {
                    anyValidNonMeta = true;

                    break;
                }
            }

            if (anyValidNonMeta)
            {
                string path = target.GetSessionPath()?.ToPureString() ?? String.Empty;

                if (path.Contains("_del", StringComparison.OrdinalIgnoreCase) == true)
                {
                    string debugInfo = string.Join(Environment.NewLine, infos.Select(i => i.Value.DbgObject?.GetDescription() ?? i.Value.ToDbgDesc()));

                    Layer.Volume.Logger.LogWarning("TryMarkDirectoryForDeletion: Failed to mark '*_del*' dir '{Path}' for removal, dbg info: {Info}", path, debugInfo);
                }

                return SystemErrorCode.DirectoryNotEmpty;
            }

            (target as DirectoryNode).MarkForDeletion(ioRequestContext);

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode SetDeleteFileInformation(IoRequestContext ioRequestContext, bool setDeleteFlag)
        {
            // TODO: Some sort of a lock
            //if ((m_FileAttributes & (uint)FileAttributes.ReadOnly) != 0)
            //{
            //    return SystemErrorCode.AccessDenied;
            //}

#warning TODO: The code here should raise "not empty" if not empty (likely including pending delete files, i.e. as long as there are handles opened this has to fail). If empty, flag should be set and the flag should prevent all subsequent handle creation attempts to the sub-tree

            SystemErrorCode error = m_Layer.Volume.TryMarkDirectoryForDeletion(ioRequestContext, GetSessionPath(), m_Layer, this);

            //MarkedForDeletionOnClose = setDeleteFlag;

            return error;
        }

        internal void MarkForDeletion(IoRequestContext ioRequestContext)
        {
            MarkedForDeletionOnClose = true;
        }
        protected override void OnLastHandleCleanedUp(IoRequestContext ioRequestContext)
        {
            if (HasDeletePending)
            {
                m_Layer.Volume.DeleteDirectory(ioRequestContext, m_Layer, this.GetSessionPath());
            }
        }

        protected override void OnLastHandleReleased(IoRequestContext ioRequestContext)
        {
            //if (HasDeletePending)
            //{
            //    m_Layer.Volume.DeleteDirectory(ioRequestContext, m_Layer, this.GetSessionPath());
            //}
        }
        internal override void CommitDeletion(IoRequestContext ioRequestContext)
        {
            Debug.Assert(MarkedForDeletionOnClose);

            MarkedForDeletionOnClose = false;

            if (m_InstantiatedSourceAccessor != null)
            {
                m_InstantiatedSourceAccessor.Release(ioRequestContext);
                m_InstantiatedSourceAccessor = null;
            }

            base.CommitDeletion(ioRequestContext);
        }

        internal bool AddChildOnMove(IoRequestContext ioRequestContext, ChildNode fileNode, CanonicObjectName targetName, bool hideExisting = false)
        {
            if (m_Children == null)
            {
                m_Children = new();
            }
            else
            {
                if (m_Children.TryGetValue(targetName, out var existingChild))
                {
                    if ((existingChild.IsDeleted == false) && (existingChild.MarkedForDeletionOnClose == false))
                    {
                        return false;
                    }

                    // Existing child can have accessors (including from above) and they may cause "deletion" which cannot proceed in name-based manner at this point
                    // Note: the removal should still be registered to make sure the file does not stick around in metadata. And since additions are registered immediately it does not make sense to defer those till "last handle is closed"
                    existingChild.RegisterForRemoval(ioRequestContext);
                    existingChild.MarkAsReplaced();
                }
            }

            m_Children[targetName] = fileNode;

            return true;
        }

        internal void RemoveChildFileOnMove(FileNode fileNode, bool hasExistingObjectOnLowerLayer)
        {
            if (hasExistingObjectOnLowerLayer == false)
            {
                m_Children.Remove(fileNode.Name);
            }
            else
            {
                FileNode stubChild = new(m_Layer, this, fileNode.Name.Clone());

                m_Children[stubChild.Name] = stubChild;

                stubChild.DbgForceDeleted();
            }
        }
        internal void RemoveChildDirectoryOnMove(DirectoryNode fileNode, bool hasExistingTargetOnLowerLayer)
        {
            if (hasExistingTargetOnLowerLayer == false)
            {
                m_Children.Remove(fileNode.Name);
            }
            else
            {
                DirectoryNode stubChild = new(m_Layer, this, fileNode.Name.Clone());

                m_Children[stubChild.Name] = stubChild;

                stubChild.DbgForceDeleted();
            }
        }

        private uint m_FileAttributes = (uint) FileAttributes.Directory;

        internal SystemErrorCode SetAttributes(IoRequestContext ioRequest, FileAttributes attributes, SecurityAttributes? securityAttributes)
        {
            //if (attributes )
            if (attributes != FileAttributes.Normal)
            {
                m_FileAttributes = (((uint)attributes & ~(uint)FileAttributes.Normal) | ((uint) FileAttributes.Directory)) & ~((uint)FileAttributes.ReparsePoint);
            }
            else
            {
                m_FileAttributes = (uint)FileAttributes.Directory;
            }

            if (securityAttributes.HasValue && ((securityAttributes.Value.TraditionalPermissions & PosixPermissions.Valid) != 0))
            {
                m_SecurityAttributes.TraditionalPermissions = securityAttributes.Value.TraditionalPermissions;
            }
            //else
            //{
            //    // TODO: I may need to rethink the "is valid", should be sort of pointless as both sets should be valid?
            //    if (m_SecurityAttributes.TraditionalPermissions == 0)
            //    {
            //        m_SecurityAttributes.TraditionalPermissions = PosixPermissions.AllAccess | PosixPermissions.Valid;
            //    }

            //    if ((attributes & FileAttributes.ReadOnly) != 0)
            //    {
            //        m_SecurityAttributes.TraditionalPermissions &= ~PosixPermissions.AllWrite;
            //    }
            //}

            if (securityAttributes.HasValue && securityAttributes.Value.UserID != SecurityAttributes.InvalidID && securityAttributes.Value.UserID != SecurityAttributes.InvalidID2)
            {
                m_SecurityAttributes.UserID = securityAttributes.Value.UserID;
            }

            if (securityAttributes.HasValue && securityAttributes.Value.GroupID != SecurityAttributes.InvalidID && securityAttributes.Value.GroupID != SecurityAttributes.InvalidID2)
            {
                m_SecurityAttributes.GroupID = securityAttributes.Value.GroupID;
            }

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode SetTimes(IoRequestContext context, DateTime creationTime, DateTime lastAccessTime, DateTime lastWriteTime)
        {
            // TODO: Deny if access rights insufficient?


            if (creationTime != DateTime.MinValue)
            {
                m_CreationTime = creationTime.ToUniversalTime();
            }

            if (lastAccessTime != DateTime.MinValue)
            {
                m_LastAccessTime = lastAccessTime.ToUniversalTime();
            }

            if (lastWriteTime != DateTime.MinValue)
            {
                m_LastWriteTime = lastWriteTime.ToUniversalTime();
            }

            return SystemErrorCode.Success;
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            // TODO: Deny if access rights insufficient?

            creationTime = m_CreationTime;
            lastAccessTime = m_LastAccessTime;
            lastWriteTime = m_LastWriteTime;

            return SystemErrorCode.Success;
        }

        internal override WriteLayerObjectDescriptor GetDbgDescriptor()
        {
            return new WriteLayerDirectoryDescriptor()
            {
                Name = this.Name.Original.Name,
                Children = m_Children?.Select(x => x.Value.GetDbgDescriptor()).OrderBy(c => c.Name).ToList()
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (m_Children != null)
                {
                    foreach (var child in m_Children)
                    {
                        child.Value.Dispose();
                    }

                    m_Children = null;
                }
            }

            base.Dispose(disposing);
        }

        internal override bool Flush(IoRequestContext ioRequestContext)
        {
            bool result = true;

            if (m_Children != null)
            {
                foreach (var child in m_Children)
                {
                    result &= child.Value.Flush(ioRequestContext);
                }
            }

            result &= base.Flush(ioRequestContext);

            return result;
        }

        internal override void ReleaseInterLayerLinks(IoRequestContext ioRequestContext)
        {
            if (m_Children != null)
            {
                foreach (var child in m_Children)
                {
                    child.Value.ReleaseInterLayerLinks(ioRequestContext);
                }
            }

            if (m_InstantiatedSourceAccessor != null)
            {
                m_InstantiatedSourceAccessor.Release(ioRequestContext);
                m_InstantiatedSourceAccessor = null;
            }

            base.ReleaseInterLayerLinks(ioRequestContext);
        }

        public DirectoryDescriptor GetDescriptor()
        {
            DirectoryDescriptor descriptor = new();

            // TODO: Locking
            lock (m_DbgLock)
            {
                descriptor.FileID = m_ObjectID;
                descriptor.Deleted = m_IsDeletedObject;
                descriptor.Attributes = m_FileAttributes;
                descriptor.CreationTime = m_CreationTime;
                descriptor.LastWriteTime = m_LastWriteTime;
                descriptor.LastAccessTime = m_LastAccessTime;
                descriptor.Name = this.Name.Original.Name;
                descriptor.SourceObject = m_InstantiatedSourceAccessor?.GetDescriptor();
                descriptor.Security = m_SecurityAttributes.ToDescriptor();
                descriptor.EAs = m_ExtendedAttributes?.Select(ea => ea.Value.GetDescriptor()).ToArray();
            }

            return descriptor;
        }
        public void InitializeFromDescriptor(IoRequestContext context, DirectoryDescriptor descriptor)
        {
            lock (m_DbgLock)
            {
                m_ObjectID = descriptor.FileID;
                m_IsDeletedObject = descriptor.Deleted;
                m_FileAttributes = descriptor.Attributes;
                m_CreationTime = descriptor.CreationTime;
                m_LastWriteTime = descriptor.LastWriteTime;
                m_LastAccessTime = descriptor.LastAccessTime;
                m_SecurityAttributes = SecurityAttributesExtensions.LoadFromDescriptor(descriptor.Security);

                //if (descriptor.SourceObject is BlaBla)
                //{
                //    m_InstantiatedSourceAccessor = blabla.GetInstantiationDescriptor();
                //}
            }

            // Deserialize EAs
            DeserializeEAs(context, descriptor.EAs);
        }

        internal void UnsafeCollectPendingFiles(List<HandleWrapper> filesWithHandles)
        {
            if (m_Children != null)
            {
                foreach (var child in m_Children)
                {
                    if (child.Value is DirectoryNode dir)
                    {
                        dir.UnsafeCollectPendingFiles(filesWithHandles);
                    }
                    else if (child.Value is FileNode file)
                    {
                        file.UnsafeRegisterHandles(filesWithHandles);
                    }
                }
            }
        }

        internal bool HasDirectoryNode(IoRequestContext ioRequestContext, CanonicObjectPathElement? path)
        {
            if (path == null)
            {
                // Self
                Debug.Assert(false, "expected?");

                return true;
            }

            CanonicObjectName current = path.Content;
            bool pushed = false;

            // Expecting HLocks up to this node or below
            if (ioRequestContext.HLockLevel.Depth < Depth + Layer.Depth)
            {
                if (ioRequestContext.HLocks.Count > 0)
                {
                    ioRequestContext.LockHierarchySubNode(current, LockMode.Read);
                }
                else
                {
                    Debug.Assert(false, "expected?");

                    ioRequestContext.LockHierarchyRootNode(Layer.Volume.RootLockContext, LockMode.Read);
                }

                pushed = true;
            }

            try
            {
                ChildNode? child0 = null;

                lock (GetContentLockObject())
                {
                    if (m_Children == null)
                    {
                        return false;
                    }

                    if (m_Children.TryGetValue(current, out child0) == false)
                    {
                        return false;
                    }
                }

                if (child0 is not DirectoryNode dir)
                {
                    return false;
                }

                return dir.HasDirectoryNode(ioRequestContext, path.Next);
            }
            finally
            {
                if (pushed)
                {
                    ioRequestContext.PopHLock(ioRequestContext);
                }
            }
        }

        internal FileDissolutionResult DissolveFile(IoRequestContext ioRequestContext, CanonicObjectPathElement pathPivot, IVolumeObjectAccessor selfAccessor)
        {
            Debug.Assert(ioRequestContext.HLocks.Peek().Mode == LockMode.Write && ioRequestContext.HLockLevel.Depth <= Depth);

            ChildNode? child = null;

            lock (GetContentLockObject())
            {
                m_Children?.TryGetValue(pathPivot.Content, out child);
            }

            if (child == null)
            {
                // TODO: Log error/unexpected?
                return FileDissolutionResult.Error;
            }

            if (pathPivot.Next != null)
            {
                if (child is not DirectoryNode dir)
                {
                    // TODO: Log error/unexpected?
                    return FileDissolutionResult.Error;
                }

                return dir.DissolveFile(ioRequestContext, pathPivot.Next, selfAccessor);
            }

            if (child is not FileNode file)
            {
                // TODO: Log error/unexpected?
                return FileDissolutionResult.Error;
            }

            var target = file;

            // There should be just single handle pending, if not abort this
            if (target.TryCommitDissolve(ioRequestContext) == false)
            {
                // TODO: Log error/unexpected ~ concurrency?
                return FileDissolutionResult.Error;
            }

            lock (GetContentLockObject())
            {
                // Children HAVE to exist...
                m_Children?.Remove(pathPivot.Content);
            }

            target.RegisterForRemoval(ioRequestContext);

            if (target.Flush(ioRequestContext) == false)
            {
                // `Flush` does not do IO for dissolved objects and should not fail
                Layer.Volume.Logger.LogCritical("Failed to flush dissolved object at {Path}", target.GetSessionPath()?.ToPureString());
            }

            target.Dispose();

            return FileDissolutionResult.Dissolved;
        }
    }

#warning TODO: Where should this live? In common I assume?
    public interface IDirectoryInstantiationSource
    {
        void GetAttributes(ref VolumeObjectAllInformation attributes, IoRequestContext context);
        SystemErrorCode GetAttributes(IoRequestContext context, out FileAttributes attributes);
        RuntimeDirectoryInstantiationSourceDescriptor GetDescriptor();
        SystemErrorCode Read(ulong cacheBlockOffset, ref BufferAdapter bytes, uint fixedSize, out uint bytesReadFromSource, IoRequestContext ioRequestContext);
        void Release(IoRequestContext ioRequestContext);
    }

    class RuntimeDirectoryInstantiationSource : IDirectoryInstantiationSource
    {
        public RuntimeDirectoryInstantiationSource(DirectoryNode owner, IVolumeObjectAccessor accessor, ILayerBase targetLayer)
        {
            m_Owner = owner;
            m_childAccessor = accessor;
            m_TargetLayer = targetLayer;
        }

        public ulong ObjectID => m_childAccessor.ObjectID;

        public IVolumeObjectAccessor m_childAccessor;
        public ILayerBase m_TargetLayer;

        public DirectoryNode m_Owner;

        public void GetAttributes(ref VolumeObjectAllInformation attributes, IoRequestContext context)
        {
#warning do not ignore the exit code
            m_childAccessor.GetAttributes(ref attributes, context);
        }

        public SystemErrorCode GetAttributes(IoRequestContext context, out FileAttributes attributes)
        {
            return m_childAccessor.GetAttributes(context, out attributes);
        }

        public RuntimeDirectoryInstantiationSourceDescriptor GetDescriptor()
        {
            return new RuntimeDirectoryInstantiationSourceDescriptor()
            {
                LayerName = m_TargetLayer?.Name ?? string.Empty,    // Can be null for IDO entries
                Path = m_childAccessor.Path.ToPureString()
            };
        }

        public SystemErrorCode Read(ulong cacheBlockOffset, ref BufferAdapter bytes, uint fixedSize, out uint bytesReadFromSource, IoRequestContext ioRequestContext)
        {
            return m_childAccessor.Read(cacheBlockOffset, ref bytes, fixedSize, out bytesReadFromSource, ioRequestContext);
        }

        public void Release(IoRequestContext ioRequestContext)
        {
            m_childAccessor?.Release(ioRequestContext);
            m_childAccessor = null;
        }
    }
    public class DirectoryInstantiationSourceDescriptorBase
    {

    }
    public class RuntimeDirectoryInstantiationSourceDescriptor : DirectoryInstantiationSourceDescriptorBase
    {
        public string LayerName { get; set; }
        public string Path { get; set; }
    }
}
