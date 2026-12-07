using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.Static
{
    internal class DirectoryNode : ChildNode
    {

        private DirectoryCfgNode m_Cfg;

        public sealed override uint ObjectID => m_Cfg.ID;


        private Dictionary<CanonicObjectName, ChildNode>? m_Children;

        public DirectoryNode(Layer layer) :
            base(layer, null, CanonicObjectName.Empty)
        {
            m_Layer = layer;

            Name = layer.TryGetMountPathName();
        }

        public DirectoryNode(Layer layer, DirectoryNode parent, CanonicObjectName name, DirectoryCfgNode cfg) :
            base(layer, parent, CanonicObjectName.Empty)
        {
            Name = name;

            m_Cfg = cfg;
            m_Parent = parent;
            m_Layer = layer;
        }

        internal void InitFromConfiguration(DirectoryCfgNode content)
        {
            m_Cfg = content;    // This sucks, I keep the entire tree here

            if (content.Children != null)
            {
                m_Children = new Dictionary<CanonicObjectName, ChildNode>();

                foreach (var child in content.Children)
                {
                    CanonicObjectName name = m_Layer.Volume.ObjectNameProvider.GetCanonicName(child.Name);

                    if (child is DirectoryCfgNode dir)
                    {
                        DirectoryNode childNode = new(m_Layer, this, name, dir);

                        m_Children[childNode.Name] = childNode;
                        childNode.InitFromConfiguration(dir);
                    }
                    else if (child is FileCfgNode file)
                    {
                        FileNode childNode = new(m_Layer, this, name, file);

                        m_Children[childNode.Name] = childNode;
                    }
                }
            }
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
            if (layerPath == null)
            {
                return TryPreCreateHandle(context, null, accessFlags, shareMode, disposition, options, out queryResult, depth);
            }

            var currentElement = layerPath.Content;

            if (m_Children.TryGetValue(currentElement, out ChildNode child) == false)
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
                return node.TryGetAccessor(context, layerPath.Next, accessFlags, shareMode, disposition, options, out queryResult, depth);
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
            attributes = FileAttributes.Directory;

            return SystemErrorCode.Success;
        }

        protected override void FillAttributesInternal(IIoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            attributes.Attributes = (uint)FileAttributes.Directory;
            attributes.FileSize = 0;
            attributes.AllocationSize = 0;
            attributes.Id = FullObjectID;
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            // TODO: Use info from metadata
            creationTime = lastAccessTime = lastWriteTime = m_Layer.Volume.CreationTime;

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

        internal IoRequestResult GetEntriesByPathIntern(IoRequestContext ioRequestContext, CanonicObjectPathElement path, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos)
        {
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

        internal override IoRequestResult GetEnumInfo(IoRequestContext ioRequestContext, out VolumeObjectEnumInfo info)
        {
            info = new VolumeObjectEnumInfo()
            {
                Attributes = (uint)FileAttributes.Directory,
                Size = 0,
                Name = Name?.Original.Name ?? String.Empty,
                CreationTime = m_Layer.Volume.CreationTime,
                LastAccessTime = m_Layer.Volume.CreationTime,
                LastWriteTime = m_Layer.Volume.CreationTime,
                Id = FullObjectID,
                Object = this
            };

            return IoRequestResult.Success;
        }
    }
}
