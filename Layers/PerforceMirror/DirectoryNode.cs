using Microsoft.Extensions.Logging;

using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Xml.Linq;

using WW.Common.PathExpressions;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Common;


namespace WW.VV.Layers.PerforceMirror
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
        /// Path that can be used to query directory content from content source (depot path or stream path, depending on layer type).
        /// </summary>
        private string m_QueryPath;

        private Dictionary<CanonicObjectName, ChildNode>? m_Children;

        public string DepotPath => m_QueryPath;

        /// <summary>
        /// Constructor for the root node.
        /// </summary>
        /// <param name="layer">Layer this node belongs to.</param>
        /// <param name="path">Depot/stream path this directory represents.</param>
        public DirectoryNode(Layer layer, string path) :
            base(layer, null, CanonicObjectName.Empty, null)
        {
            Name = layer.TryGetMountPathName();

            m_QueryPath = path;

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

#warning This should not exist as "optional explicit", should be defined from source!!
            // m_QueryPath = directory.ExplicitDepotPath ?? (parent.DepotPath + "/" + name.Original.Name);

            // Or maybe not - maybe I should really just be using proper "stream-based" directory path and query properly?
            m_QueryPath = (parent.DepotPath + "/" + name.Original.Name);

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

        internal ChildNode? GetObjectByPath(CanonicObjectPathElement layerPath)
        {
            if (layerPath == null)
            {
                return this;
            }

            var currentElement = layerPath.Content;

            if (m_Children.TryGetValue(currentElement, out ChildNode child) == false)
            {
                // No such child -> no luck
                return null;
            }

            if (layerPath.Next == null)
            {
                // It has to be the target
                return child;
            }

            // Else the child has to be a directory
            if (child is DirectoryNode node)
            {
                return node.GetObjectByPath(layerPath.Next);
            }

            // Mismatch - expected deeper path and found a file
            // TODO: Support alternate file streams in here?
            return null;
        }

        internal IVolumeObjectInfo? TryGetAccessor(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult, uint depth)
        {
            EnsureContentIsInitialized(context);

            if (layerPath == null)
            {
                return TryPreCreateHandle(context, null, accessFlags, shareMode, disposition, options, out queryResult, depth);
            }

            var currentElement = layerPath.Content;

            if ((m_Children == null) || (m_Children.TryGetValue(currentElement, out ChildNode? child) == false))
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
                return child.TryPreCreateHandle(context, null, accessFlags, shareMode, disposition, options, out queryResult, depth + 1);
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

            EnsureContentIsInitialized(ioRequestContext as IoRequestContext);  // TODO: Cast/proper handling!!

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

        internal override void Finalize0(IoRequestContext ioRequestContext)
        {
            if (m_Children != null)
            {
                foreach (var child in m_Children)
                {
                    child.Value.Finalize0(ioRequestContext);
                }
            }

            base.Finalize0(ioRequestContext);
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
            m_P4Handle = Layer.IsStream ? this.Layer.ContentServer.GetStreamDirectoryHandle(context.ServerCtx, Layer.Server, m_QueryPath, Layer.Revision, Layer.Revision) : this.Layer.ContentServer.GetDirectoryHandle(context.ServerCtx, Layer.Server, m_QueryPath, Layer.Revision, Layer.Revision);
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
            EnsureContentIsInitialized(ioRequestContext);

            if (path != null)
            {
                if (m_Children.TryGetValue(path.Content, out var child) == false)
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
            ioRequestContext.Logger.LogTrace("Invoked method '{Method}' on '{Path}'", nameof(GetEntriesByPathIntern), this.DepotPath);

            if (m_Children != null)
            {
                foreach (var child in m_Children)
                {
                    ioRequestContext.Logger.LogTrace("Processing child '{Name}'", child.Key?.Original?.Name);

                    if (infos.ContainsKey(child.Key))
                    {
                        ioRequestContext.Logger.LogTrace("Skipped");

                        continue;
                    }

                    try
                    {
                        // Add entry for said child
                        IoRequestResult result = child.Value.GetEnumInfo(ioRequestContext, out var info);

                        if (result.IsFailure)
                        {
                            ioRequestContext.Logger.LogWarning("Failed to get enum info for '{Name}'", child.Key?.Original?.Name);

                            return result;
                        }

                        infos[child.Key] = info;
                    }
                    catch (NullReferenceException)
                    {
                        m_Layer.Volume.Logger.LogCritical("P4 mirror layer (dir): NRE: '{Name1}', '{Name2}', '{Name3}', '{Name4}', {Path}, {Child}", Name, Name?.Original, Name?.Original?.Name, Name?.Canonic, this.DepotPath, child.Key?.Original?.Name);

                        throw;
                    }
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
                Attributes = (uint)FileAttributes.Directory,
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
    }
}
