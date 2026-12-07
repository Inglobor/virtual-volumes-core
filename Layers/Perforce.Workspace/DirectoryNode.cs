using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Xml.Linq;

using WW.Common.PathExpressions;
using WW.VV.Common.Configuration;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Layers.Local;
using WW.VV.Common;


namespace WW.VV.Layers.Perforce.Workspace
{
    /// <summary>
    /// Lazily-initialized representation of content source directory.
    /// </summary>
    /// <remarks>
    /// Contents of the instance, including the child collection, are inialized lazily.
    /// Initialization is done in "ensure.." method invoked at the beginning of _public_ method calls.
    /// "Ensure" handles the check-and-init and blocks callers. Init involves IO so blocking may
    /// take non-trivial time. Member access beyond the "Ensure" is done _without_ locks since
    /// members are not supposed to change beyond the scope of "Ensure" itself.
    /// </remarks>
    internal class DirectoryNode : ChildNode
    {
        /// <summary>
        /// Logical path of the directory within the workspace.
        /// </summary>
        private string m_NodePrefix;

        private Dictionary<CanonicObjectName, ChildNode>? m_Children;

        public string NodePrefix => m_NodePrefix;

        /// <summary>
        /// Constructor for the root node.
        /// </summary>
        /// <param name="layer">Layer this node belongs to.</param>
        /// <param name="nodePrefix">Logical prefix of this node within the workspace.</param>
        public DirectoryNode(Layer layer) :
            base(layer, null, CanonicObjectName.Empty, null)
        {
            m_NodePrefix = null;
            Name = layer.TryGetMountPathName();

            m_CreationTimeUtc = m_LastWriteTimeUtc = m_LastAccessTimeUtc = DateTime.UtcNow;
        }

        /// <summary>
        /// Constructor for the root node.
        /// </summary>
        /// <param name="layer">Layer this node belongs to.</param>
        /// <param name="nodePrefix">Logical prefix of this node within the workspace.</param>
        public DirectoryNode(Layer layer, string? nodePrefix) :
            base(layer, null, CanonicObjectName.Empty, null)
        {
            m_NodePrefix = nodePrefix;

            m_CreationTimeUtc = m_LastWriteTimeUtc = m_LastAccessTimeUtc = DateTime.UtcNow;
        }

        /// <summary>
        /// Constructor for inner nodes.
        /// </summary>
        /// <param name="layer"></param>
        /// <param name="parent"></param>
        /// <param name="name"></param>
        public DirectoryNode(Layer layer, DirectoryNode parent, CanonicObjectName name, IP4DirectoryInfo directory) :
            base(layer, parent, name, directory.ID)
        {
            m_Layer = layer;
            m_Parent = parent;

            m_NodePrefix = parent.NodePrefix + "/" + name.Original.Name;

            m_CreationTimeUtc = DateTime.UtcNow;
            m_LastWriteTimeUtc = DateTime.UtcNow;
            m_LastAccessTimeUtc = DateTime.UtcNow;

            // TODO interpret the `directory` when it has some meaningful content
        }

        public static string? SanitizeDepotPath(string path)
        {
            if (path == null)
            {
                return path;
            }

            if (path.EndsWith("/..."))
            {
                return path.Substring(0, path.Length - "/...".Length);
            }

            if (path.EndsWith("/"))
            {
                return path.Substring(0, path.Length - "/".Length);
            }

            return path;
        }

        /// <summary>
        /// Constructor for remapped nodes.
        /// </summary>
        /// <param name="layer"></param>
        /// <param name="parent"></param>
        /// <param name="name"></param>
        public DirectoryNode(Layer layer, DirectoryNode parent, CanonicObjectName name, string depotPath, bool depotPathIsLogical = true) :
            base(layer, parent, name, 0)    // TODO
        {
            m_Layer = layer;
            m_Parent = parent;

            m_NodePrefix = depotPathIsLogical ? m_Layer.RootDepotPath + "/" + SanitizeDepotPath(depotPath)! : SanitizeDepotPath(depotPath)!;

            m_CreationTimeUtc = DateTime.UtcNow;
            m_LastWriteTimeUtc = DateTime.UtcNow;
            m_LastAccessTimeUtc = DateTime.UtcNow;

            // TODO interpret the `directory` when it has some meaningful content
        }

        internal IVolumeObjectInfo? TryGetAccessor(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult, uint depth)
        {
            EnsureContentIsInitialized(context);

            if (layerPath == null)
            {
                return TryPreCreateHandle(context, accessFlags, shareMode, disposition, options, out queryResult, depth);
            }

            var currentElement = layerPath.Content;

            if ((m_Children == null) || (m_Children.TryGetValue(currentElement, out ChildNode child) == false))
            {
                // No such child -> no luck
                queryResult = new VOIQueryResult
                {
                    PathError = true,
                    ParentFound = (layerPath.Next == null)
                };

                return null;
            }

            // Child found, I want to work with it -> lock it hierarchy-wise if necessary
            if (context.HLockLevel.Depth == depth && context.HLockLevel.Mode == LockMode.Read)
            {
                context.LockHierarchySubNode(currentElement, LockMode.Read);
            }

            if (layerPath.Next == null)
            {
                // It has to be the target
                return child.TryPreCreateHandle(context, accessFlags, shareMode, disposition, options, out queryResult, depth + 1);
            }

            // Else the child has to be a directory
            if (child is DirectoryNode node)
            {
                return node.TryGetAccessor(context, layerPath.Next, accessFlags, shareMode, disposition, options, out queryResult, depth + 1);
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

        internal override SystemErrorCode GetAttributes(IIoRequestContext context, out FileAttributes attributes)
        {
            attributes = (FileAttributes.Directory | m_Attributes);

            return SystemErrorCode.Success;
        }

        protected override void FillAttributesInternal(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            // TODO: Make sure this only gets called in public entry points!

            EnsureContentIsInitialized((IoRequestContext) ioRequestContext);

            attributes.Attributes = (uint)(FileAttributes.Directory | m_Attributes);
            attributes.FileSize = 0;
            attributes.AllocationSize = 0;

            attributes.Id = ObjectID;

            attributes.CreationTime = m_CreationTimeUtc.ToInteropFileTime();
            attributes.LastAccessTime = m_LastAccessTimeUtc.ToInteropFileTime();
            attributes.LastWriteTime = m_LastWriteTimeUtc.ToInteropFileTime();

            attributes.SecurityAttributes = new() { TraditionalPermissions = PosixPermissions.DefaultDirectoryPermissions };
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            // TODO: Make sure this only gets called in public entry points!

            EnsureContentIsInitialized(context);

            creationTime = m_CreationTimeUtc;
            lastAccessTime = m_LastAccessTimeUtc;
            lastWriteTime = m_LastWriteTimeUtc;

            return SystemErrorCode.Success;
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

        protected bool m_Initialized = false;

        //private readonly object m_InitializationLock = new();
        // This is known to be "not safe", but I should never be exposing these objects (even as interfaces, right?) outside.
        protected object InitializationLock => this;

        private IP4ObjectHandle? m_P4Handle;
        private bool m_HandleIsInitialized;

        private void EnsureHandleIsInitializedUnsafe(SubContext context)
        {
            if (m_HandleIsInitialized)
            {
                return;
            }

            // TODO: Use ErrorCode
            m_P4Handle = this.Layer.ContentServer.GetDirectoryHandle(context.ServerCtx, Layer.Server, Layer.WorkspaceName, m_NodePrefix);
            m_HandleIsInitialized = true;
        }

        class IgnorePatternContext
        {
            public List<CanonicObjectName> Path { get;set; } = new List<CanonicObjectName>();
            public PerforceStreamMappingNodeSematics Semantics { get; internal set; }

            public int Depth => Path.Count;

            internal bool IsMatch(DirectoryNode directoryNode, CanonicObjectName name, IP4FileSystemObjectInfo childObject)
            {
                var ignorePattern = PxPattern<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>.Parse(Semantics.IgnorePattern, '/', "...");
                List<CanonicObjectName> reverseObjectPath = new() { name };

                directoryNode.CollectReverseObjectPath(reverseObjectPath, Depth);

                // Now do the matching between the pattern and the path at appropriate depth
                var objectPath = reverseObjectPath.Reverse<CanonicObjectName>().Select(e => e.Original.Name);

                return ignorePattern.IsMatch(objectPath);
            }
        }

        private void CollectReverseObjectPath(List<CanonicObjectName> reverseObjectPath, int depth)
        {
            if (depth == 0)
            {
                return;
            }

            reverseObjectPath.Add(Name);
            m_Parent?.CollectReverseObjectPath(reverseObjectPath, depth - 1);
        }

        private void CollectIgnorePatterns(List<IgnorePatternContext> patterns, List<CanonicObjectName> path)
        {
            path.Add(Name);

            m_Parent?.CollectIgnorePatterns(patterns, path);
        }

        protected virtual void EnsureContentIsInitialized(IoRequestContext context)
        {
            lock (InitializationLock)
            {
                if (m_Initialized)
                {
                    return;
                }

                var layerContext = Layer.GetSubContext(context);

                EnsureHandleIsInitializedUnsafe(layerContext);

                // Query the content server!
                // TODO: infos should not be an array, either enumerable or some span?
                if (this.Layer.ContentServer.EnumerateDirectory(layerContext.ServerCtx, m_P4Handle!, out var childObjects) == false)
                {
                    this.Layer.Volume.Fail("Failed to query P4 content.");

                    return;
                }

                List<IgnorePatternContext> ignorePatterns = new();

                CollectIgnorePatterns(ignorePatterns, new());

                #warning TODO ~ continue with those ignore patterns!


                // TODO Go through the infos!

                // TODO: Where do I get this from/what do I base this on with P4 - change timestamp? Store/get some additional info (first revision/last add)?
                //m_CreationTimeUtc = byHandleInfo.CreationTime.AsTime.ToUniversalTime();
                //m_LastAccessTimeUtc = byHandleInfo.LastAccessTime.AsTime.ToUniversalTime();
                //m_LastWriteTimeUtc = byHandleInfo.LastWriteTime.AsTime.ToUniversalTime();

                //m_Attributes = (FileAttributes)byHandleInfo.FileAttributes;

                //var info = new DirectoryInfo(m_ContentPath);
                //var childObjects = info.GetFileSystemInfos();

                if (childObjects != null)
                {
                    m_Children = new Dictionary<CanonicObjectName, ChildNode>(childObjects.Length);

                    foreach (var childObject in childObjects)
                    {
                        CanonicObjectName name = m_Layer.Volume.GetCanonicObjectName(childObject.Name);

                        // Try to filter the child out based on the name/logical path
                        bool ignore = false;

                        foreach (var ignorePattern in ignorePatterns)
                        {
                            if (ignorePattern.IsMatch(this, name, childObject))
                            {
                                ignore = true;

                                break;
                            }
                        }

                        if (ignore)
                        {
                            continue;
                        }

                        if (childObject is IP4DirectoryInfo directory)
                        {
                            m_Children[name] = new DirectoryNode(m_Layer, this, name, directory);
                        }
                        else if (childObject is IP4FileInfo file)
                        {
                            m_Children[name] = new FileNode(m_Layer, this, name, file);
                        }
                        else
                        {
                            // TODO Introduce some generic "fail" with more private behavior (throw/assert per configuration etc.)
                            System.Diagnostics.Debug.Assert(false, "Unexpected");
                        }
                    }
                }

                m_Initialized = true;
            }
        }

        // Attributes
        private DateTime m_CreationTimeUtc;
        private DateTime m_LastAccessTimeUtc;
        private DateTime m_LastWriteTimeUtc;

        private FileAttributes m_Attributes;

        internal IoRequestResult GetEntriesByPathIntern(IoRequestContext ioRequestContext, CanonicObjectPathElement path, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos)
        {
            // ioRequestContext.Logger.LogInformation("Invoked method '{method}' on '{path}'", nameof(GetEntriesByPathIntern), this.DepotPath);

            EnsureContentIsInitialized(ioRequestContext);

            if (path != null)
            {
                if (m_Children == null || m_Children.TryGetValue(path.Content, out var child) == false)
                {
                    return IoRequestResult.Success;
                }

                if (child is not DirectoryNode childDir)
                {
                    return IoRequestResult.Success;
                }

                return childDir.GetEntriesByPathIntern(ioRequestContext, path.Next, infos);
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
                    IoRequestResult result = child.Value.GetEnumInfo(ioRequestContext, out var info);

                    if (result.IsFailure)
                    {
                        return result;
                    }

                    infos[child.Key] = info;
                }
            }

            // Add special entries
            if (infos.ContainsKey(m_Layer.Volume.CurrentFolderMetaName) == false)
            {
                IoRequestResult result = GetEnumInfo(ioRequestContext, out var ei);

                if (result.IsFailure)
                {
                    return result;
                }

                ei.Name = m_Layer.Volume.CurrentFolderMetaName.Original.Name;

                infos[m_Layer.Volume.CurrentFolderMetaName] = ei;
            }

            if (infos.ContainsKey(m_Layer.Volume.ParentFolderMetaName) == false)
            {
                if (m_Parent != null)
                {
                    IoRequestResult result = m_Parent.GetEnumInfo(ioRequestContext, out var ei);

                    if (result.IsFailure)
                    {
                        return result;
                    }

                    ei.Name = m_Layer.Volume.ParentFolderMetaName.Original.Name;

                    infos[m_Layer.Volume.ParentFolderMetaName] = ei;
                }
                else
                {
                    IoRequestResult result = GetEnumInfo(ioRequestContext, out var ei);

                    if (result.IsFailure)
                    {
                        return result;
                    }

                    ei.Name = m_Layer.Volume.ParentFolderMetaName.Original.Name;

                    infos[m_Layer.Volume.ParentFolderMetaName] = ei;
                }
            }

            return IoRequestResult.Success;
        }

        internal override IoRequestResult GetEnumInfo(IoRequestContext context, out VolumeObjectEnumInfo info)
        {
            EnsureContentIsInitialized(context);

            info = new VolumeObjectEnumInfo()
            {
                Attributes = (uint) FileAttributes.Directory,
                Size = 0,
                Name = Name?.Original.Name ?? String.Empty,
                CreationTime = m_CreationTimeUtc,
                LastAccessTime = m_LastAccessTimeUtc,
                LastWriteTime = m_LastWriteTimeUtc,
                SecurityAttributes = new() { TraditionalPermissions = PosixPermissions.DefaultDirectoryPermissions },
                Id = ObjectID,
                Object = this
            };

            return IoRequestResult.Success;
        }

        internal override SystemErrorCode GetSecurityAttributes(IIoRequestContext context, out SecurityAttributes attributes)
        {
            attributes = new() { TraditionalPermissions = PosixPermissions.DefaultDirectoryPermissions };

            return SystemErrorCode.Success;
        }

        internal void CollectObjectsWithHandles(IoRequestContext ioRequestContext, List<ChildNode> objectsWithHandles)
        {
            if (m_Children == null)
            {
                return;
            }

            foreach (var child in m_Children)
            {
                if (child.Value.HasHandlesPending())
                {
                    objectsWithHandles.Add(child.Value);
                }

                if (child.Value is DirectoryNode subDirectory)
                {
                    subDirectory.CollectObjectsWithHandles(ioRequestContext, objectsWithHandles);
                }
            }
        }

        /// <summary>
        /// Finds layer's directory node corresponding to given path.
        /// </summary>
        internal DirectoryNode? GetNodeByPath(IoRequestContext ioRequestContext, CanonicObjectPathElement? path)
        {
            if (path == null)
            {
                return this;
            }

            EnsureContentIsInitialized(ioRequestContext);

            if (m_Children == null)
            {
                return null;
            }

            if (m_Children.TryGetValue(path.Content, out ChildNode? child) == false)
            {
                return null;
            }

            if (child is not DirectoryNode dir)
            {
                return null;
            }

            return dir.GetNodeByPath(ioRequestContext, path.Next);
        }

        /// <summary>
        /// Checks for matching counterparts to current node's content in local layer provided, and removes them from target layer.
        /// </summary>
        /// <param name="localLayer">Path within local layer corresponding to volume path of this directory node.</param>
        internal bool RevertLocalLayerMatches(IoRequestContext ioRequestContext, LocalContentModificationTracker changeTracker, Local.Layer localLayer, CanonicObjectPath? layerPath, bool acquireHLock = false)
        {
            //if (acquireHLock)
            //{
            //    if (ioRequestContext.HLocks.Count > 0)
            //    {
            //        ioRequestContext.PushHierarchyLock(ioRequestContext.HLocks.Peek().BoundContext.GetSubLock(ioRequestContext, Name, LockMode.Read));
            //    }
            //    else
            //    {
            //        ioRequestContext.PushHierarchyLock(Layer.Volume.RootLockContext.Acquire(ioRequestContext, LockMode.Read));
            //    }
            //}

            try
            {
                Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos = new();
                CanonicObjectPathBuilder builder0 = new CanonicObjectPathBuilder();

                if (layerPath != null)
                {
                    builder0.Append(layerPath);
                }

                IoRequestResult res = localLayer.GetEntriesByPath(ioRequestContext, builder0.ToCanonicObjectPath(), infos, out bool _);

                if (res.IsFailure)
                {
                    m_Layer.Volume.Logger.LogCritical("Unexpected: enum failure: {Path}, {Error}", layerPath, res.Result);

                    return false;
                }

                EnsureContentIsInitialized(ioRequestContext);

                if (m_Children == null)
                {
                    // TODO: This is unexpected and indicates `Ensure...` failure - which should be communicated from there properly instead
                    m_Layer.Volume.Logger.LogCritical("Unexpected: no children at {Path}", layerPath);

                    return false;
                }

                foreach (var child in m_Children)
                {
                    // Check whether this object exists in local layer per enum info
                    if (infos.TryGetValue(child.Key, out VolumeObjectEnumInfo objectInfo) == false)
                    {
                        // Does not exist -> I can skip processing this child, be it a file or directory
                        continue;
                    }

                    CanonicObjectPathBuilder builder = new CanonicObjectPathBuilder();

                    if (layerPath != null)
                    {
                        builder.Append(layerPath);
                    }

                    builder.Append(ioRequestContext, child.Key);

                    if (child.Value is FileNode file)
                    {
                        if ((objectInfo.Attributes & (uint)FileAttributes.Directory) != 0)
                        {
                            // Local object is a directory -> no comparison, abort
                            changeTracker.ReportLocalDirectoryReplacingWorkspaceFile(ioRequestContext, GetSessionPath(ioRequestContext), objectInfo);

                            continue;
                        }

                        // Local object is a file -> comparison necessary
                        // Short-circuit on deal-breaking differences
                        if (objectInfo.IsDeleted)
                        {
                            changeTracker.ReportLocalDeletedFile(ioRequestContext, GetSessionPath(ioRequestContext), objectInfo);

                            continue;
                        }

                        if (objectInfo.Size != file.GetFileSize(ioRequestContext))
                        {
                            changeTracker.ReportLocalDifferentFile(ioRequestContext, GetSessionPath(ioRequestContext), objectInfo);

                            continue;
                        }

                        FileDissolutionResult res1 = TryDissolveFile(ioRequestContext, localLayer, ref builder0, child, file);

                        if (res1 == FileDissolutionResult.FilesDiffer)
                        {
                            changeTracker.ReportLocalDifferentFile(ioRequestContext, GetSessionPath(ioRequestContext), objectInfo);

                            continue;
                        }
                        else if (res1 == FileDissolutionResult.Error)
                        {
                            m_Layer.Volume.Logger.LogError("Could not try-melt file {Path}+{Name}", builder0.ToCanonicObjectPath(), child.Key);

                            return false;
                        }
                    }
                    else if (child.Value is DirectoryNode directory)
                    {
                        // Check local layer has directory node for this path
                        if ((objectInfo.Attributes & (uint)FileAttributes.Directory) == 0)
                        {
                            // Local object is a file -> no comparison, abort
                            changeTracker.ReportLocalFileReplacingWorkspaceDirectory(ioRequestContext, GetSessionPath(ioRequestContext), objectInfo);

                            continue;
                        }

                        if (directory.RevertLocalLayerMatches(ioRequestContext, changeTracker, localLayer, builder.ToCanonicObjectPath(), acquireHLock: true) == false)
                        {
                            return false;
                        }
                    }
                    else
                    {
                        m_Layer.Volume.Logger.LogCritical("Unexpected child type {Type}", child.Value.GetType().FullName);

                        return false;
                    }
                }

                foreach (var localLayerChild in infos)
                {
                    if (m_Children.ContainsKey(localLayerChild.Key))
                    {
                        continue;
                    }

                    if (localLayerChild.Key.Canonic.Name == "." || localLayerChild.Key.Canonic.Name == "..")
                    {
                        // TODO: I should be handling this in a better way!!!
                        continue;
                    }

                    changeTracker.ReportLocalObjectInWorkspaceFolder(ioRequestContext, GetSessionPath(ioRequestContext), localLayerChild.Value);
                }
            }
            finally
            {
                //if (acquireHLock)
                //{
                //    ioRequestContext.PopHLock(ioRequestContext);
                //}
            }

            return true;
        }

        private FileDissolutionResult TryDissolveFile(IoRequestContext ioRequestContext, Local.Layer localLayer, ref CanonicObjectPathBuilder builder0, KeyValuePair<CanonicObjectName, ChildNode> child, FileNode file)
        {
            // `depth` is not relevant here
            IVolumeObjectInfo? protoHandle = file.TryPreCreateHandle(ioRequestContext, VoAccessFlags.ReadData, VoShareModeX.Read, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, out VOIQueryResult queryResult, depth: 0);

            if (protoHandle == null)
            {
                m_Layer.Volume.Logger.LogError("Failed to get proto handle for workspace layer file {Path}: {Error}", file.GetSessionPath()?.ToPureString(), queryResult.SystemErrorCode);

                return FileDissolutionResult.Error;
            }

            IVolumeObjectAccessor workspaceFileAccessor = protoHandle.GetCompatibleAccessor(ioRequestContext);

            try
            {
                CanonicObjectPathBuilder builder = new();

                // TODO: This is not local layer path but a session path??
                builder.Append(builder0.ToCanonicObjectPath());
                builder.Append(ioRequestContext, child.Key);

                // TODO: `depth`?
                IVolumeObjectInfo? protoHandle2 = localLayer.TryGetVolumeObjectInfo(ioRequestContext, builder.ToCanonicObjectPathElements(), VoAccessFlags.ReadData, VoShareModeX.None, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, false, out queryResult, depth: 0);

                if (protoHandle2 == null)
                {
                    m_Layer.Volume.Logger.LogError("Failed to get proto handle for local layer file {Path}: {Error}", file.GetSessionPath()?.ToPureString(), queryResult.SystemErrorCode);

                    return FileDissolutionResult.Error;
                }

                IVolumeObjectAccessor localFileAccessor = protoHandle2.GetCompatibleAccessor(ioRequestContext);

                try
                {
                    // Compare the contents using accessors
                    int bufferSize = ioRequestContext.ScratchSpace.Length;
                    byte[] scratchSpace2 = new byte[ioRequestContext.ScratchSpace.Length];

                    BufferAdapter workspaceFileBuffer = new(ioRequestContext.ScratchSpace);
                    BufferAdapter localFileBuffer = new(scratchSpace2);

                    ulong bytesToProcess = file.GetFileSize(ioRequestContext);
                    ulong bytesProcessed = 0;

                    while (bytesProcessed < bytesToProcess)
                    {
                        SystemErrorCode workspaceReadRes = workspaceFileAccessor.Read(bytesProcessed, ref workspaceFileBuffer, (uint) bufferSize, out uint workspaceBytesRead, ioRequestContext);
                        SystemErrorCode localReadRes = localFileAccessor.Read(bytesProcessed, ref localFileBuffer, (uint) bufferSize, out uint localBytesRead, ioRequestContext);

                        if (workspaceReadRes != SystemErrorCode.Success)
                        {
                            m_Layer.Volume.Logger.LogError("Failed to read workspace file {Path}: {Error}", file.GetSessionPath()?.ToPureString(), workspaceReadRes);

                            return FileDissolutionResult.Error;
                        }

                        if (localReadRes != SystemErrorCode.Success)
                        {
                            m_Layer.Volume.Logger.LogError("Failed to read local file {Path}: {Error}", file.GetSessionPath()?.ToPureString(), localReadRes);

                            return FileDissolutionResult.Error;
                        }

                        if (workspaceBytesRead != localBytesRead)
                        {
                            return FileDissolutionResult.FilesDiffer;
                        }

                        if (ioRequestContext.ScratchSpace.Take((int) workspaceBytesRead).SequenceEqual(scratchSpace2.Take((int) localBytesRead)) == false)
                        {
                            return FileDissolutionResult.FilesDiffer;
                        }

                        bytesProcessed += workspaceBytesRead;

                        if (workspaceBytesRead != bufferSize)
                        {
                            // Expecting end of file
                            if (bytesProcessed != bytesToProcess)
                            {
                                m_Layer.Volume.Logger.LogError("Unexpected IO when comparing files at {Path}: reads are not at the end of file but did not fill buffer either (eof is {EndOffset}, total read is {Processed}, last read was {CurrentReadLength})", file.GetSessionPath()?.ToPureString(), bytesToProcess, bytesProcessed, workspaceBytesRead);
                                Debug.Assert(false, "Unexpected: buffered read did not fill buffer while also not at the end of file");

                                return FileDissolutionResult.Error;
                            }
                        }
                    }

                    m_Layer.Volume.Logger.LogInformation("When comparing files at {Path}: content is deemed matching, attempting to dissolve local file", file.GetSessionPath()?.ToPureString());

                    return localLayer.TryDissolveFile(ioRequestContext, builder.ToCanonicObjectPath(), localFileAccessor);
                }
                finally
                {
                    localFileAccessor.Release(ioRequestContext);
                }
            }
            finally
            {
                workspaceFileAccessor.Release(ioRequestContext);
            }
        }
    }

    /// <summary>
    /// Temporary helper for tracking local changes to workspace content.
    /// </summary>
    public class LocalContentModificationTracker
    {
        private ILogger m_Logger;

        public LocalContentModificationTracker(ILogger logger)
        {
            m_Logger = logger;
        }

        /// <summary>
        /// Reports workspace file which is deleted locally.
        /// </summary>
        internal void ReportLocalDeletedFile(IoRequestContext ioRequestContext, CanonicObjectPath? canonicObjectPath, VolumeObjectEnumInfo objectInfo)
        {
            // TODO more structured handling
            m_Logger.LogInformation("Modification tracker: file `{Path}/{Name}` is present in workspace but is locally deleted", canonicObjectPath?.ToPureString() ?? String.Empty, objectInfo.Name);
        }

        /// <summary>
        /// Reports workspace file which is changed locally.
        /// </summary>
        internal void ReportLocalDifferentFile(IoRequestContext ioRequestContext, CanonicObjectPath? canonicObjectPath, VolumeObjectEnumInfo objectInfo)
        {
            // TODO more structured handling
            m_Logger.LogInformation("Modification tracker: file `{Path}/{Name}` is changed locally", canonicObjectPath?.ToPureString() ?? String.Empty, objectInfo.Name);
        }

        /// <summary>
        /// Reports workspace file which is being replaced by local directory.
        /// </summary>
        internal void ReportLocalDirectoryReplacingWorkspaceFile(IoRequestContext ioRequestContext, CanonicObjectPath? canonicObjectPath, VolumeObjectEnumInfo objectInfo)
        {
            // TODO more structured handling
            m_Logger.LogInformation("Modification tracker: file `{Path}/{Name}` is present in workspace but is a directory locally", canonicObjectPath?.ToPureString() ?? String.Empty, objectInfo.Name);
        }

        /// <summary>
        /// Reports workspace directory which being replaced by local file.
        /// </summary>
        internal void ReportLocalFileReplacingWorkspaceDirectory(IoRequestContext ioRequestContext, CanonicObjectPath? canonicObjectPath, VolumeObjectEnumInfo objectInfo)
        {
            // TODO more structured handling
            m_Logger.LogInformation("Modification tracker: `directory {Path}/{Name}` is present in workspace but is a file locally", canonicObjectPath?.ToPureString() ?? String.Empty, objectInfo.Name);
        }

        /// <summary>
        /// Reports local file or directory present within a directory containted in workspace.
        /// </summary>
        internal void ReportLocalObjectInWorkspaceFolder(IoRequestContext ioRequestContext, CanonicObjectPath? canonicObjectPath, VolumeObjectEnumInfo objectInfo)
        {
            // TODO more structured handling
            m_Logger.LogInformation("Modification tracker: object `{Path}/{Name}` is not present in workspace but exists locally", canonicObjectPath?.ToPureString() ?? String.Empty, objectInfo.Name);
        }
    }
}
