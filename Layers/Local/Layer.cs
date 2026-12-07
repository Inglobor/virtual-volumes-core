using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Common.Serialization;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Stores;
using WW.VV.Layers.Local.Storage;

namespace WW.VV.Layers.Local
{
    class SubContext : ISubContext
    {
        // Hierarchy locks taken are only valid for the duration of the request.
        private Stack<HandleWrapper> m_WrapperCache = new();

        public HandleWrapper AcquireHandleWrapper()
        {
            if (m_WrapperCache.Count > 0)
            {
                return m_WrapperCache.Pop();
            }

            return new HandleWrapper();
        }
        public void ReleaseHandleWrapper(HandleWrapper context)
        {
            context.Clear();
            m_WrapperCache.Push(context);
        }
    }

    /// <summary>
    /// Implements read-only layer providing static content.
    /// </summary>
    public class Layer: WW.VV.Core.LayerBase, ISerializableLayer
    {
        private DirectoryNode m_Root;

        public const ulong RootID = 1;

        class LayerContextFactory : ISubContextFactory
        {
            public LayerContextFactory()
            {
            }

            public ISubContext Create()
            {
                return new SubContext();
            }
        }

        private int m_LayerRequestSubContextIndex;

        internal SubContext GetSubContext(IoRequestContext context)
        {
            return context.GetSubContext<SubContext>(m_LayerRequestSubContextIndex);
        }

        public Layer(Volume owner, uint order):
            base(owner, order)
        {
            m_LayerRequestSubContextIndex = owner.RegisterFactory(new LayerContextFactory());
        }

        public void Initialize(Configuration configuration)
        {
#warning TODO: Base initialize - derive configuration from some common base
            base.BaseInitialize(configuration);

            m_Root = new DirectoryNode(this, RootID);

            IsWriteable = true;

            Deserialize();
            //Volume.Storage.Initialize()


        }

        private void Deserialize()
        {
            Volume.Storage.RegisterLayer(this);
        }

        public override IVolumeObjectInfo? TryGetVolumeObjectInfo(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, bool allowPathCreation, out VOIQueryResult queryResult, uint depth)
        {
            // I should never be entering this without a lock for this level (or lower)
            Debug.Assert(context.HLockLevel.Depth >= depth || context.HLockLevel.Mode == LockMode.Write, "Hieararchy lock expected: either any lock covering current level, or write lock covering higher level");

            return m_Root.TryGetAccessor(context, layerPath, accessFlags, shareMode, disposition, options, allowPathCreation, out queryResult, depth);
        }

        public void DeserializeFromObjectInfo(DirectoryManifest? rootDescriptor, Dictionary<ulong, Dictionary<ulong, ObjectInitContext>> updates)
        {
            // Go through the tree and/or updates!
            ulong maxID = 0;
            using IoRequestContext context = Volume.CreateRequestContext();

            context.LockHierarchyRootNode(Volume.RootLockContext, LockMode.Read);

            try
            {
                m_Root.Deserialize(context, rootDescriptor, updates, ref maxID);
            }
            finally
            {
                // TODO: Should the locking bit be public at all? Likely not, should be acquired on higher level
                context.PopHLocks(context);
            }

            Volume.SanitizeNextObjectID(maxID);

            if (updates.Count != 0)
            {
                Volume.Logger.LogCritical("There are updates left following load-time frame application (layer {Name}): {Count}", Name, updates.Count);

                foreach (var updates1 in updates.Take(3))
                {
                    Volume.Logger.LogError("\tUpdate set for {Key} ({Count}): {Value}", updates1.Key, updates1.Value.Count, updates1.Value.First());
                }
            }
        }

        public ILayerSerializationContext CreateSerializationContext()
        {
            return new FrameSerializationContext();
        }
        public ILayerMergeContext CreateStorageMergeContext()
        {
            return new MergeContext() { m_Layer = this };
        }
        public ILayerLoadContext CreateStorageLoadContext()
        {
            return new MergeContext() { m_Layer = this };
        }

        public override bool InstantiateFromSource(IoRequestContext context, CanonicObjectPath path, LayerBase sourceLayer, uint depth)
        {
            return m_Root.EnsureDerivedFileSystemObject(context, path, sourceLayer, depth);
        }

        public override IoRequestResult GetEntriesByPath(IoRequestContext ioRequestContext, CanonicObjectPath canonicObjectPath, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos, out bool terminalNode)
        {
            terminalNode = false;

            PathCompatibilityResult result = base.GetLayerPath(canonicObjectPath, out var layerSpecificPath);

            if (result == PathCompatibilityResult.Mismatch)
            {
                // Nothing to process here
                return IoRequestResult.Success;
            }

            if (result == PathCompatibilityResult.LayerPrefix)
            {
                base.GetEntryForLayerPrefix(ioRequestContext, canonicObjectPath, infos);

                return IoRequestResult.Success;
            }

            m_Root.GetEntriesByPathIntern(ioRequestContext, layerSpecificPath, infos);

            return IoRequestResult.Success;
        }

        public override SystemErrorCode MoveFileWithHLs(IoRequestContext ioRequestContext, LayerBase layer, IVolumeObjectAccessor sourceAccessor, bool replaceIfExists, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot)
        {
            return m_Root.MoveFileWithHLs(ioRequestContext, sourceAccessor, replaceIfExists, sourcePathPivot, targetPathPivot, Depth);
        }
        public override SystemErrorCode MoveDirectoryWithHLs(IoRequestContext ioRequestContext, LayerBase layer, IVolumeObjectAccessor sourceAccessor, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot)
        {
            return m_Root.MoveDirectoryWithHLs(ioRequestContext, sourceAccessor, sourcePathPivot, targetPathPivot, Depth);
        }

        public override SystemErrorCode DeleteFile(IoRequestContext ioRequestContext, CanonicObjectPathElement path)
        {
            return m_Root.DeleteFile(ioRequestContext, path);
        }
        public override SystemErrorCode DeleteDirectory(IoRequestContext ioRequestContext, CanonicObjectPathElement path)
        {
            return m_Root.DeleteDirectory(ioRequestContext, path);
        }

        public override SystemErrorCode TryMarkDirectoryForDeletion(IoRequestContext ioRequestContext, CanonicObjectPathElement path, object targetHint)
        {
            return m_Root.TryMarkDirectoryForDeletion(ioRequestContext, path);
        }

        public DynamicContentDescriptor DbgGetDescriptor()
        {
            return new DynamicContentDescriptor()
            {
                Order = this.Order,
                Root = m_Root.GetDbgDescriptor() as WriteLayerDirectoryDescriptor
            };
        }

        public override void OnBeforeUnmount()
        {
            // TODO: At this point I should prevent all future "create file" ops

            List<HandleWrapper> fileHandles = new();

            m_Root.UnsafeCollectPendingFiles(fileHandles);

            Volume.Logger.LogInformation("Local layer has {Count} handles pending before unmount.", fileHandles.Count);

            foreach (var handle in fileHandles)
            {
                if ((handle.Flags & HandleFlags.CleanedUp) == HandleFlags.CleanedUp)
                {
                    // I don't care/worry about these
                    Volume.Logger.LogInformation("\t[Pending: {Pending}] {File} - flags {Flags}", handle.Pending, handle.Path.ToPureString(), handle.Flags);
                }
                else
                {
                    Volume.Logger.LogError("\t[Pending: {Pending}] {File} - flags {Flags}", handle.Pending, handle.Path.ToPureString(), handle.Flags);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (m_Root != null)
                {
                    m_Root.Dispose();
                    m_Root = null!;
                }
            }

            base.Dispose(disposing);
        }

        public override bool Flush(IoRequestContext ioRequestContext)
        {
            if (m_Root?.Flush(ioRequestContext) == false)
            {
                Volume.Logger.LogError("Failed to finalize layer {Name}, recent layer changes may not get persisted", Name);

                return false;
            }

            return true;
        }

        public override void ReleaseInterLayerLinks(IoRequestContext ioRequestContext)
        {
            m_Root?.ReleaseInterLayerLinks(ioRequestContext);
        }

        /// <summary>
        /// Dissolves file if possible.
        /// </summary>
        public FileDissolutionResult TryDissolveFile(IoRequestContext ioRequestContext, CanonicObjectPath? path, IVolumeObjectAccessor selfAccessor)
        {
            if (path == null)
            {
                // Path does not point to a file.
                return FileDissolutionResult.Error;
            }

            return m_Root.DissolveFile(ioRequestContext, path.Root, selfAccessor);
        }
    }

#warning TODO: I should synchronize operations on the wrapper with respect to wrapper lifetime (pending ops have refs, cannot release till last ref goes)

    [Flags]
    enum HandleFlags
    {
        None = 0,
        CleanedUp = 1,
        ForDeletedObject = 2
    }

    class FrameSerializationContext : ILayerSerializationContext
    {
        private FrameManifest m_Manifest = new();

        //m_Manifest
        public void SerializeObject(ISerializableObject childNode)
        {
            if (childNode is FileNode file)
            {
                var desc = file.GetDescriptor();

                m_Manifest.Files.Add(new FrameFileDescriptor() { File = desc, ParentID = file.Parent?.ID ?? 0 });
            }
            else if (childNode is DirectoryNode dir)
            {
                var desc = dir.GetDescriptor();

                m_Manifest.Dirs.Add(new FrameDirectoryDescriptor() { Dir = desc, ParentID = dir.Parent?.ID ?? 0 });
            }
            else
            {
                Debug.Assert(false, "Unexpected type?");
            }
        }
        public FrameManifest DbgManifest => m_Manifest;

        public void AddContent(ILayerMergeContext layerMergeContext)
        {
            (layerMergeContext as MergeContext).AddFrameContent(m_Manifest);
        }
        public void AddContent(ILayerLoadContext layerMergeContext)
        {
            (layerMergeContext as MergeContext).AddFrameContent(m_Manifest);
        }

        public void LoadFrom(string name)
        {
            FrameManifest? frameManifest = ObjectSerializer.DeserializeFromJson<FrameManifest>(Path.Combine(name, "manifest.json.gz"), new()
            {
                Compressed = true,
                Converters = [new FrameContentBlockDescriptorJsonConverter()]
            });

            if (frameManifest == null)
            {
                // TODO: Logging?
                throw new InvalidOperationException();
            }

            m_Manifest = frameManifest;
        }

        public Dictionary<FileBlockKey, FileBlockPlacement> GetFileBlockData()
        {
            if (DbgManifest.ContentBocks == null)
            {
                return new();
            }

            Dictionary<FileBlockKey, FileBlockPlacement> result = new(DbgManifest.ContentBocks.Count);

            foreach(var entry in DbgManifest.ContentBocks)
            {
                result[new FileBlockKey(entry.FileID, entry.Offset)] = new() { Segment = entry.FrameSegmentIndex, Fragmented = entry.Fragmented };
            }

            return result;
        }

        public void Complete(string manifestDir)
        {
            var manifest = DbgManifest;

            ObjectSerializer.SerializeToJson(manifest, Path.Combine(manifestDir, "manifest.json.gz"), new()
            {
                Compressed = true,
                Converters = [new FrameContentBlockDescriptorJsonConverter()]
            });
        }

        public void AddBlock(ISerializableObject fileNode, FileBlockPlacement info_FrameStreamBlockOffset, CacheBlock block)
        {
            DbgManifest.ContentBocks.Add(new FrameContentBlockDescriptor() { FileID = fileNode.ID, Offset = block.Offset, FrameSegmentIndex = info_FrameStreamBlockOffset.Segment, Fragmented = info_FrameStreamBlockOffset.Fragmented, Length = block.ValidBytes });
        }

        public void AddRemovedObject(RemovedObjectInfo info)
        {
            m_Manifest.RemovedObjects ??= new();
            m_Manifest.RemovedObjects.Add(new() { FsoID = info.ID, ParentID = info.ParentID ?? 0 });
        }

        public void AddRemovedObject0(ISerializableObject childNode)
        {
            if (m_Manifest.RemovedObjects == null)
            {
                m_Manifest.RemovedObjects = new();
            }

            if (childNode is FileNode file)
            {
                m_Manifest.RemovedObjects.Add(new() { FsoID = childNode.ID, ParentID = file.Parent?.ID ?? 0 });
            }
            else if (childNode is DirectoryNode dir)
            {
                m_Manifest.RemovedObjects.Add(new() { FsoID = childNode.ID, ParentID = dir.Parent?.ID ?? 0 });
            }
            else
            {
                Debug.Assert(false, "Unexpected type?");
            }
        }
    }



    struct ObjectPlacementKey : IEquatable<ObjectPlacementKey>
    {
        public ulong ParentID { get; init; }
        public ulong ID { get; init; }

        public override bool Equals([NotNullWhen(true)] object? obj)
        {
            if (obj is ObjectPlacementKey other)
            {
                return Equals(other);
            }
            else
            {
                return false;
            }
        }

        public bool Equals(ObjectPlacementKey other)
        {
            return ((ParentID == other.ParentID) && (ID == other.ID));
        }
        public override int GetHashCode()
        {
            return (ParentID.GetHashCode() ^ ID.GetHashCode());
        }
    }

    class MergeContext : ILayerMergeContext, ILayerLoadContext
    {
        internal Layer m_Layer;

        Dictionary<ObjectPlacementKey, ObjectInitContext> modifiedObjects = new();
        Dictionary<ulong, ulong> parentalMap = new();


        public void AddBaseContent(string name)
        {
            StableContentManifest? stableContentManifest = ObjectSerializer.DeserializeFromJson<StableContentManifest>(Path.Combine(name, "manifest.json.gz"), new()
            {
                Compressed = true
            });

            if (stableContentManifest == null)
            {
                // TODO Logging
                throw new InvalidOperationException();
            }

            m_StableContentManifest = stableContentManifest;
        }

        public void AddFrameContent(FrameManifest frameManifest)
        {
            if (frameManifest.Dirs != null)
            {
                foreach (var dir in frameManifest.Dirs)
                {
                    ObjectPlacementKey key = new() { ParentID = dir.ParentID, ID = dir.Dir.FileID };

                    if (modifiedObjects.TryGetValue(key, out var dirInitContext) == false)
                    {
                        modifiedObjects[key] = dirInitContext = new ObjectInitContext() { Mode = ObjectInitMode.AddedOrUpdated, Descriptor = dir.Dir };
                    }
                    else
                    {
                        dirInitContext.Descriptor = dir.Dir;
                        dirInitContext.Mode = ObjectInitMode.AddedOrUpdated;
                    }

                    parentalMap[dir.Dir.FileID] = dir.ParentID;
                }
            }

            foreach (var file in frameManifest.Files)
            {
                ObjectPlacementKey key = new() { ParentID = file.ParentID, ID = file.File.FileID };

                if (modifiedObjects.TryGetValue(key, out var initContext) == false)
                {
                    modifiedObjects[key] = initContext = new ObjectInitContext() { Mode = ObjectInitMode.AddedOrUpdated, Descriptor = file.File };
                }
                else
                {
                    initContext.Descriptor = file.File;
                    initContext.Mode = ObjectInitMode.AddedOrUpdated;
                }

                parentalMap[file.File.FileID] = file.ParentID;
            }

            if (frameManifest.RemovedObjects != null)
            {
                foreach (var objectID in frameManifest.RemovedObjects)
                {
                    ulong parentID = objectID.ParentID;
                    ObjectPlacementKey key = new() { ParentID = parentID, ID = objectID.FsoID };

                    if (modifiedObjects.TryGetValue(key, out var initContext) == false)
                    {
                        modifiedObjects[key] = initContext = new ObjectInitContext() { Mode = ObjectInitMode.Deleted };
                    }
                    else
                    {
                        // TODO: This is semi-legit, can happen as apparently the "removed object" list is not unique.
                        // Debug.Assert(initContext.IsAddedOrUpdated, "Expecting `IsAddedOrUpdated` mode?");

                        initContext.Descriptor = null;
                        initContext.Mode = ObjectInitMode.Deleted;
                    }
                }
            }
        }

        private StableContentManifest m_StableContentManifest;

        public bool HasName => (contextName != null);

        public void ResolveManifest(ILogger logger, string manifestRootPath, List<ulong> obsoleteFileIDs)
        {
            var updatesPerDir = modifiedObjects.GroupBy(o => o.Key.ParentID).ToDictionary(o => o.Key, o => o.ToDictionary(i => i.Key.ID, i => i.Value));

            if (m_StableContentManifest == null)
            {
                m_StableContentManifest = new();
            }

            UpdateManifest(logger, m_StableContentManifest, updatesPerDir, obsoleteFileIDs);

            string xrootPath = Path.Combine(manifestRootPath, contextName);
            string manifestPath = Path.Combine(xrootPath, "manifest.json.gz");

            // Store the manifest
            {
                Directory.CreateDirectory(xrootPath);

                ObjectSerializer.SerializeToJson(m_StableContentManifest, manifestPath, new()
                {
                    Compressed = true
                });
            }

            string idFilePath = Path.Combine(xrootPath, "id");

            File.WriteAllText(idFilePath, m_Layer.Name);
        }

        private void UpdateManifest(ILogger logger, StableContentManifest stableContentManifest, Dictionary<ulong, Dictionary<ulong, ObjectInitContext>> updatesPerDir, List<ulong> obsoleteFileIDs)
        {
            if (stableContentManifest.Root == null)
            {
                const ulong RootID = 1;

                // TODO: Clarify this, I should perhaps use some "other" ID?
                // TODO: This totally is layer-specific serialization
                stableContentManifest.Root = new() { Self = new() { FileID = RootID } };
            }

            UpdateManifestSection(stableContentManifest.Root, updatesPerDir, obsoleteFileIDs);

            if (updatesPerDir.Count != 0)
            {
                logger.LogCritical("There are updates left following frame application (layer {Name}): {Count}", contextName, updatesPerDir.Count);

                foreach (var updates in updatesPerDir.Take(10))
                {
                    logger.LogError("\tUpdate set for directory `{Key}` contains {Count} item(s): {Value}", updates.Key, updates.Value.Count, string.Join("; ", updates.Value.Take(10)));
                }
            }
        }

        private void UpdateManifestSection(DirectoryManifest node, Dictionary<ulong, Dictionary<ulong, ObjectInitContext>> updatesPerDir, List<ulong> obsoleteFileIDs)
        {
            if (updatesPerDir.TryGetValue(node.Self.FileID, out var updates))
            {
                updatesPerDir.Remove(node.Self.FileID);
            }

            HashSet<ulong> idsSeen = new();

            if (updates != null)
            {
                // There are some changes to be done within this node
                Dictionary<ulong, DirectoryManifest> subDirs = node.Dirs?.ToDictionary(n => n.Self.FileID) ?? new();
                Dictionary<ulong, FileDescriptor> subFiles = node.Files?.ToDictionary(n => n.FileID) ?? new();

                foreach (var update in updates)
                {
                    if (update.Value.IsDeleted)
                    {
                        if (subDirs.TryGetValue(update.Key, out DirectoryManifest? manifest))
                        {
                            subDirs.Remove(update.Key);

                            DeleteUpdatesRecursively(manifest, updatesPerDir, obsoleteFileIDs);
                        }
                        else if (subFiles.Remove(update.Key))
                        {
                            obsoleteFileIDs.Add(update.Key);
                        }
                        else
                        {
                            // This is still valid scenario when a file is added and removed in the same frame. Frames currently
                            // don't distinguish between "added" and "modified" so it is possible stray delete remains.
                            // Debug.Assert(false);

                            obsoleteFileIDs.Add(update.Key);
                        }
                    }
                    else if (update.Value.Descriptor is FileDescriptor file)
                    {
                        // Add or replace
                        subFiles[file.FileID] = file;
                    }
                    else if (update.Value.Descriptor is DirectoryDescriptor dir)
                    {
                        // Add or replace
                        if (subDirs.TryGetValue(dir.FileID, out var dirManifest) == false)
                        {
                            subDirs[dir.FileID] = new() { Self = dir };
                        }
                        else
                        {
                            dirManifest.Self = dir;
                        }
                    }
                    else
                    {
                        Debug.Assert(false);
                    }
                }

                node.Dirs = subDirs?.Values.ToArray();
                node.Files = subFiles?.Values.ToArray();
            }

            if (node.Dirs != null)
            {
                foreach (var dir in node.Dirs)
                {
                    UpdateManifestSection(dir, updatesPerDir, obsoleteFileIDs);
                }
            }
        }

        /// <summary>
        /// Removes updates for this entry and its sub-nodes as this node is being deleted.
        /// </summary>
        private void DeleteUpdatesRecursively(DirectoryManifest entry, Dictionary<ulong, Dictionary<ulong, ObjectInitContext>> updates, List<ulong> obsoleteFileIDs)
        {
            if (entry.Dirs != null)
            {
                foreach (var dir in entry.Dirs)
                {
                    DeleteUpdatesRecursively(dir, updates, obsoleteFileIDs);
                }
            }

            if (entry.Files != null)
            {
                foreach (var file in entry.Files)
                {
                    obsoleteFileIDs.Add(file.FileID);
                }
            }

            updates.Remove(entry.Self.FileID);
        }

        private string contextName;

        public void BindName(string name)
        {
            contextName = name;
        }

        public void ResolveToLayer()
        {
            GetSerializedObjectTree(out WW.VV.Layers.Local.Storage.DirectoryManifest? root, out var updates);

            m_Layer.DeserializeFromObjectInfo(root, updates);
        }

        private void GetSerializedObjectTree(out DirectoryManifest? contentRoot, out Dictionary<ulong, Dictionary<ulong, ObjectInitContext>> updatesPerDir)
        {
            // Load the stable tree, if any
            contentRoot = m_StableContentManifest?.Root;

            updatesPerDir = modifiedObjects.GroupBy(o => o.Key.ParentID).ToDictionary(o => o.Key, o => o.ToDictionary(i => i.Key.ID, i => i.Value));
        }



        private void CreateContentImageIndex(DirectoryManifest node, Dictionary<ulong, ObjectDescriptor> index, Dictionary<ulong, ulong> parentalMap)
        {
            AddObject(node.Self, index);

            if (node.Dirs != null)
            {
                foreach (var child in node.Dirs)
                {
                    CreateContentImageIndex(child, index, parentalMap);
                    parentalMap[child.Self.FileID] = node.Self.FileID;
                }
            }

            if (node.Files != null)
            {
                foreach (var child in node.Files)
                {
                    AddObject(child, index);
                    parentalMap[child.FileID] = node.Self.FileID;
                }
            }
        }

        private void AddObject(ObjectDescriptor objectDescriptor, Dictionary<ulong, ObjectDescriptor> index)
        {
            if (index.TryGetValue(objectDescriptor.FileID, out var existingObject))
            {
                throw new InvalidOperationException($"Stable content corrupted: duplicate ID '{objectDescriptor.FileID}' detected");
            }

            index[objectDescriptor.FileID] = objectDescriptor;
        }

        private class ObjectDescriptorInitContext
        {
            public ObjectDescriptor ObjectDesc { get; set; }
            public DirectoryDescriptor ParentDesc { get; set; }
        }

        private void CreateContentImageIndex(DirectoryManifest? contentRoot, out Dictionary<ulong, ObjectDescriptor> index, out Dictionary<ulong, ulong> parentalMap)
        {
            index = new();
            parentalMap = new();

            if (contentRoot != null)
            {
                CreateContentImageIndex(contentRoot, index, parentalMap);
            }
        }
    }


    public class ObjectInitContext
    {
        public ObjectDescriptor Descriptor { get; set; }

        public ObjectInitMode Mode { get; set; }

        public bool IsAddedOrUpdated => ((Mode == ObjectInitMode.Updated) || (Mode == ObjectInitMode.Added) || (Mode == ObjectInitMode.AddedOrUpdated));
        public bool IsDeleted => (Mode == ObjectInitMode.Deleted);

        public override string ToString()
        {
            return $"{Mode} - {Descriptor}";
        }
    }

    public enum FileDissolutionResult
    {
        Dissolved,
        FilesDiffer,
        Error
    }
}
