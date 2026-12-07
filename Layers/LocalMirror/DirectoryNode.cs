
using System.Diagnostics;

using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;
using WW.VV.Core.Helpers;
using WW.VV.Common;


namespace WW.VV.Layers.LocalMirror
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
        private string m_ContentPath;

        private Dictionary<CanonicObjectName, ChildNode>? m_Children;

        public DirectoryNode(Layer layer, string contentPath, DirectoryNode? parent = null) :
             this(layer, parent, null, contentPath)
        {
            Name = layer.TryGetMountPathName();
        }

        public DirectoryNode(Layer layer, DirectoryNode parent, CanonicObjectName name, string contentPath) :
            base(layer, parent, CanonicObjectName.Empty)
        {
            m_Layer = layer;
            m_Parent = parent;

            Name = name;
            m_ContentPath = contentPath;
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
            EnsureContentIsInitialized();

            if (layerPath == null)
            {
                return TryPreCreateHandle(context, null, accessFlags, shareMode, disposition, options, out queryResult, depth);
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

        internal override SystemErrorCode GetAttributes(IoRequestContext context, out FileAttributes attributes)
        {
            attributes = (FileAttributes.Directory | m_Attributes);

            return SystemErrorCode.Success;
        }

        protected override void FillAttributesInternal(IoRequestContext ioRequestContext, ref VolumeObjectAllInformation attributes)
        {
            // TODO: Make sure this only gets called in public entry points!

            EnsureContentIsInitialized();

            attributes.Attributes = (uint) (FileAttributes.Directory | m_Attributes);
            attributes.FileSize = 0;
            attributes.AllocationSize = 0;
            attributes.SecurityAttributes = new() { TraditionalPermissions = PosixPermissions.AllAccess };

            // TODO!!!
            attributes.Id = FileID;
            attributes.CreationTime = m_CreationTimeUtc.ToInteropFileTime();
            attributes.LastAccessTime = m_LastAccessTimeUtc.ToInteropFileTime();
            attributes.LastWriteTime = m_LastWriteTimeUtc.ToInteropFileTime();
        }

        internal SystemErrorCode GetTimes(IoRequestContext context, out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime)
        {
            // TODO: Make sure this only gets called in public entry points!

            EnsureContentIsInitialized();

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

        private bool m_Initialized = false;
        private readonly object m_InitializationLock = new();

        private void EnsureContentIsInitialized()
        {
            lock (m_InitializationLock)
            {
                if (m_Initialized)
                {
                    return;
                }

                Platform_GetDirectoryInfo();

                var info = new DirectoryInfo(m_ContentPath);
                var childObjects = info.GetFileSystemInfos();

                if (childObjects.Length != 0)
                {
                    m_Children = new Dictionary<CanonicObjectName, ChildNode>(childObjects.Length);

                    foreach (var childObject in childObjects)
                    {
                        CanonicObjectName name = m_Layer.Volume.GetCanonicObjectName(childObject.Name);

                        if (childObject is DirectoryInfo directory)
                        {
                            m_Children[name] = new DirectoryNode(m_Layer, this, name, childObject.FullName);
                        }
                        else if (childObject is FileInfo file)
                        {
                            m_Children[name] = new FileNode(m_Layer, this, name, childObject.FullName);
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

        private void Platform_GetDirectoryInfo()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                IntPtr payload = WinAPI.Native.CreateFile(m_ContentPath, WinAPI.Native.EFileAccess.Synchronize, WinAPI.Native.EFileShare.Read, IntPtr.Zero, WinAPI.Native.ECreationDisposition.OpenExisting, WinAPI.Native.EFileAttributes.BackupSemantics, IntPtr.Zero);

                Debug.Assert(payload.ToInt64() != 0);

                var byHandleInfo = new WinAPI.Native.BY_HANDLE_FILE_INFORMATION();
                bool result = WinAPI.Native.GetFileInformationByHandle(payload, ref byHandleInfo);

                Debug.Assert(result);

                WinAPI.Native.CloseHandle(payload);

                FileID = byHandleInfo.FileIndex;

                m_CreationTimeUtc = byHandleInfo.CreationTime.AsTime.ToUniversalTime();
                m_LastAccessTimeUtc = byHandleInfo.LastAccessTime.AsTime.ToUniversalTime();
                m_LastWriteTimeUtc = byHandleInfo.LastWriteTime.AsTime.ToUniversalTime();

                m_Attributes = (FileAttributes)byHandleInfo.FileAttributes;
            }
            else
            {
                DirectoryInfo byHandleInfo = new DirectoryInfo(m_ContentPath);

                // TODO: Use `fstat`
                FileID = m_ObjectID;

                m_CreationTimeUtc = byHandleInfo.CreationTime.ToUniversalTime();
                m_LastAccessTimeUtc = byHandleInfo.LastAccessTime.ToUniversalTime();
                m_LastWriteTimeUtc = byHandleInfo.LastWriteTime.ToUniversalTime();

                m_Attributes = byHandleInfo.Attributes;
            }
        }

        // Attributes
        private DateTime m_CreationTimeUtc;
        private DateTime m_LastAccessTimeUtc;
        private DateTime m_LastWriteTimeUtc;

        private FileAttributes m_Attributes;

        public ulong FileID { get; private set; }

        internal void GetEntriesByPathIntern(IoRequestContext ioRequestContext, CanonicObjectPathElement path, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos)
        {
            EnsureContentIsInitialized();

            if (path != null)
            {
                if (m_Children.TryGetValue(path.Content, out var child) == false)
                {
                    return;
                }

                if (child is not DirectoryNode childDir)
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
                    infos[child.Key] = child.Value.GetEnumInfo();
                }
            }

            // Add special entries
            if (infos.ContainsKey(m_Layer.Volume.CurrentFolderMetaName) == false)
            {
                var ei = GetEnumInfo();

                ei.Name = m_Layer.Volume.CurrentFolderMetaName.Original.Name;

                infos[m_Layer.Volume.CurrentFolderMetaName] = ei;
            }

            if (infos.ContainsKey(m_Layer.Volume.ParentFolderMetaName) == false)
            {
                if (m_Parent != null)
                {
                    var ei = m_Parent.GetEnumInfo();

                    ei.Name = m_Layer.Volume.ParentFolderMetaName.Original.Name;

                    infos[m_Layer.Volume.ParentFolderMetaName] = ei;
                }
                else
                {
                    var ei = GetEnumInfo();

                    ei.Name = m_Layer.Volume.ParentFolderMetaName.Original.Name;

                    infos[m_Layer.Volume.ParentFolderMetaName] = ei;
                }
            }
        }

        internal override VolumeObjectEnumInfo GetEnumInfo()
        {
            EnsureContentIsInitialized();

            return new VolumeObjectEnumInfo()
            {
                Attributes = (uint) FileAttributes.Directory,
                Size = 0,
                Name = Name?.Original.Name ?? String.Empty,
                CreationTime = m_CreationTimeUtc,
                LastAccessTime = m_LastAccessTimeUtc,
                LastWriteTime = m_LastWriteTimeUtc,
                SecurityAttributes = new() { TraditionalPermissions = PosixPermissions.AllAccess },
                Id = FileID,
                Object = this
            };
        }
    }
}
