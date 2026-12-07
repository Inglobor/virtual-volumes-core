using Microsoft.Extensions.Logging;

using System.Collections.Generic;
using System.Diagnostics;
using System.Dynamic;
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


namespace WW.VV.Layers.Filter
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
        private Dictionary<CanonicObjectName, ChildNode>? m_Children;

        /// <summary>
        /// Configuration defining contents of this node. If set, child nodes are not initialized yet.
        /// </summary>
        private DirectoryConfiguration? m_NodeConfiguration;

        private FilterMode m_ContentMode;
        private FilterMode m_DefaultContentMode;

        /// <summary>
        /// Constructor for the root node.
        /// </summary>
        /// <param name="layer">Layer this node belongs to.</param>
        /// <param name="nodeConfiguration">Configuration defining this node, if any.</param>bool 
        public DirectoryNode(Layer layer, DirectoryConfiguration? nodeConfiguration) :
            base(layer, null, CanonicObjectName.Empty, null)
        {
            if (nodeConfiguration == null)
            {
                throw new InvalidOperationException("Layer configuration invalid");
            }

            Name = layer.TryGetMountPathName();

            m_DefaultContentMode = FilterMode.Include;

            if (nodeConfiguration.AllowsAnyContentIncluded(m_DefaultContentMode) == false)
            {
                m_IsDeletedObject = true;
            }
            else
            {
                m_NodeConfiguration = nodeConfiguration;
            }
        }

        private IVolumeObjectAccessor? m_SourceAccessor;

        /// <summary>
        /// Constructor for inner nodes.
        /// </summary>
        /// <param name="layer"></param>
        /// <param name="parent"></param>
        /// <param name="name"></param>
        public DirectoryNode(Layer layer, DirectoryNode parent, CanonicObjectName name, DirectoryConfiguration nodeConfiguration, IVolumeObjectAccessor? accessor, FilterMode parentMode) :
            base(layer, parent, name, 0)
        {
            m_Layer = layer;
            m_Parent = parent;
            m_DefaultContentMode = parentMode;

            if (nodeConfiguration.AllowsAnyContentIncluded(parentMode) == false)
            {
                Debug.Assert(accessor == null);

                m_IsDeletedObject = true;
            }
            else
            {
                Debug.Assert(accessor != null);

                m_NodeConfiguration = nodeConfiguration;
                m_SourceAccessor = accessor;
            }
        }

        internal IVolumeObjectInfo? TryGetAccessor(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, out VOIQueryResult queryResult, uint depth)
        {
            if (layerPath == null)
            {
                return TryPreCreateHandle(context, null, accessFlags, shareMode, disposition, options, out queryResult, depth);
            }

            EnsureContentIsInitialized(context);

            var currentElement = layerPath.Content;

            if ((m_Children == null) || (m_Children.TryGetValue(currentElement, out ChildNode? child) == false))
            {
                // No such child -> no luck
                queryResult = new VOIQueryResult
                {
                    PathError = true,
                    ParentFound = (layerPath.Next == null),
                    IsDeleted = m_IsDeletedObject || (m_ContentMode == FilterMode.Exclude) || (m_ContentMode == FilterMode.ExcludeChildren)
                };

                return null;
            }

            // Child found, I want to work with it -> lock it hierarchy-wise if necessary
            if (context.HLockLevel.Depth == depth && context.HLockLevel.Mode == LockMode.Read)
            {
                context.LockHierarchySubNode(currentElement, LockMode.Read);
            }

            // If the child is a directory just descend. This ensures directory's content, too
            if (child is DirectoryNode node)
            {
                return node.TryGetAccessor(context, layerPath.Next, accessFlags, shareMode, disposition, options, out queryResult, depth + 1);
            }

            // Else expecting terminal node ~ file
            if (layerPath.Next == null)
            {
                // It has to be the target
                return child.TryPreCreateHandle(context, null, accessFlags, shareMode, disposition, options, out queryResult, depth + 1);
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
            if (m_SourceAccessor != null)
            {
                return m_SourceAccessor.GetAttributes(context, out attributes);
            }

            attributes = default;

            return SystemErrorCode.InvalidFunction;
        }

        protected override void FillAttributesInternal(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            // TODO: Make sure this only gets called in public entry points!..?

            if (m_SourceAccessor != null)
            {
                m_SourceAccessor.GetAttributes(ref attributes, ioRequestContext);
            }
            else
            {
                attributes = default;
            }
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            if (m_SourceAccessor != null)
            {
                return m_SourceAccessor.GetTimes(out creationTime, out lastAccessTime, out lastWriteTime, context);
            }

            creationTime = default;
            lastAccessTime = default;
            lastWriteTime = default;

            return SystemErrorCode.InvalidFunction;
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

            m_SourceAccessor?.Release(ioRequestContext);
            m_SourceAccessor = null;

            base.Finalize0(ioRequestContext);
        }


        protected bool m_Initialized = false;

        //private readonly object m_InitializationLock = new();
        // This is known to be "not safe", but I should never be exposing these objects (even as interfaces, right?) outside.
        protected object InitializationLock => this;

        private void CollectReverseObjectPath(List<CanonicObjectName> reverseObjectPath, int depth)
        {
            if (depth == 0)
            {
                return;
            }

            reverseObjectPath.Add(Name);
            m_Parent?.CollectReverseObjectPath(reverseObjectPath, depth - 1);
        }

        protected void EnsureContentIsInitialized(IoRequestContext context)
        {
            lock (InitializationLock)
            {
                if (m_Initialized)
                {
                    return;
                }

                m_ContentMode = m_NodeConfiguration?.Mode ?? FilterMode.None;

                if (m_ContentMode == FilterMode.None)
                {
                    m_ContentMode = m_DefaultContentMode;
                }

                if (m_ContentMode == FilterMode.None)
                {
                    // TODO?
                    m_ContentMode = FilterMode.Exclude;
                }

                if (m_Parent == null)
                {
                    CanonicObjectPath? path = this.GetSessionPath(context);

                    VOAQueryResult res1 = new();
                    IVolumeObjectAccessor? childAccessor = m_Layer.Volume.GetVolumeObjectAccessorNoHLock(context, path, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res1);

                    if (res1.SystemErrorCode != SystemErrorCode.Success)
                    {
                        context.Logger.LogWarning("Non-success error code {Code} from source object query type while establishing node {Path}", res1.SystemErrorCode, path);
                    }

                    m_SourceAccessor = childAccessor;
                }

                if (m_NodeConfiguration?.Children != null)
                {
                    m_Children = new Dictionary<CanonicObjectName, ChildNode>(m_NodeConfiguration.Children.Count);

                    foreach (var childObject in m_NodeConfiguration.Children)
                    {
                        CanonicObjectName name = m_Layer.Volume.GetCanonicObjectName(childObject.Name);

                        if (childObject is DirectoryConfiguration directory)
                        {
                            // If the child dir is to be excluded, just create "deleted" object
                            // If not, find accessor from lower layers and use it as source for the directory.
                            //   If there's no such accessor, don't create the object

                            if (directory.AllowsAnyContentIncluded(m_ContentMode) == false)
                            {
                                m_Children[name] = new DirectoryNode(m_Layer, this, name, directory, null, m_ContentMode);
                            }
                            else
                            {
                                CanonicObjectPath? path = this.GetSessionPath(context);

                                if (path == null)
                                {
                                    CanonicObjectPathBuilder builder = new();

                                    builder.Append(context, name);
                                    path = builder.ToCanonicObjectPath()!;
                                }
                                else
                                {
                                    path.Append(name);
                                }

                                VOAQueryResult res1 = new();
                                IVolumeObjectAccessor? childAccessor = m_Layer.Volume.GetVolumeObjectAccessorNoHLock(context, path, VoAccessFlags.Synchronize, VoShareModeX.Any, VoCreationDispositionX.OpenExisting, VoAccessorOptions.Standard, m_Layer, ref res1);

                                if (res1.SystemErrorCode != SystemErrorCode.Success)
                                {
                                    context.Logger.LogWarning("Non-success error code {Code} from source object query type while establishing node {Path}", res1.SystemErrorCode, path);
                                }

                                if (childAccessor != null)
                                {
                                    m_Children[name] = new DirectoryNode(m_Layer, this, name, directory, childAccessor, m_ContentMode);
                                }
                            }
                        }
                        else
                        {
                            context.Logger.LogError("Unsupported child object type in node configuration: {Type}", childObject.GetType().FullName);
                        }
                    }
                }

                m_NodeConfiguration = null;
                m_Initialized = true;
            }
        }

        internal IoRequestResult GetEntriesByPathIntern(IoRequestContext ioRequestContext, CanonicObjectPathElement path, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos, out bool terminalNode)
        {
            terminalNode = false;

            EnsureContentIsInitialized(ioRequestContext);

            if (m_IsDeletedObject)
            {
                terminalNode = true;

                return IoRequestResult.Success;
            }

            if (path != null)
            {
                // Descend if possible
                if ((m_Children == null) || (m_Children.TryGetValue(path.Content, out var child) == false))
                {
                    // There is no explicit setting available for the node
                    if ((m_ContentMode == FilterMode.Exclude) || (m_ContentMode == FilterMode.ExcludeChildren))
                    {
                        // Current node excludes elements by default - this sub-path is excluded as well and should therefore be ignored
                        terminalNode = true;
                    }

                    return IoRequestResult.Success;
                }

                if (child is not DirectoryNode childDir)
                {
                    return IoRequestResult.Success;
                }

                return childDir.GetEntriesByPathIntern(ioRequestContext, path.Next, infos, out terminalNode);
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

            terminalNode = ((m_ContentMode == FilterMode.Exclude) || (m_ContentMode == FilterMode.ExcludeChildren));

            return IoRequestResult.Success;
        }

        internal override IoRequestResult GetEnumInfo(IoRequestContext context, out VolumeObjectEnumInfo info)
        {
            if (m_SourceAccessor != null)
            {
                VolumeObjectAllInformation allInfo = new();

                SystemErrorCode errorCode = m_SourceAccessor.GetAttributes(ref allInfo, context);

                if (errorCode != SystemErrorCode.Success)
                {
                    info = default;

                    return new(false);
                }

                info = new VolumeObjectEnumInfo()
                {
                    Attributes = (uint) allInfo.Attributes,
                    IsDeleted = m_IsDeletedObject,
                    Size = 0,
                    Name = Name?.Original.Name ?? String.Empty,
                    CreationTime = DateTime.FromFileTimeUtc((long) allInfo.CreationTime.ToUlongFileTime()),
                    LastAccessTime = DateTime.FromFileTimeUtc((long) allInfo.LastAccessTime.ToUlongFileTime()),
                    LastWriteTime = DateTime.FromFileTimeUtc((long) allInfo.LastWriteTime.ToUlongFileTime()),
                    Id = allInfo.Id,
                    Object = this
                };

                return IoRequestResult.Success;

            }
            else if (m_IsDeletedObject)
            {
                info = new()
                {
                    IsDeleted = true,
                    Name = Name?.Original.Name ?? String.Empty,
                    Attributes = (uint) FileAttributes.Directory,
                    Object = this
                };

                return IoRequestResult.Success;
            }

            info = default;

            return new IoRequestResult(false);
        }
    }
}
