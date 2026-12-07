using System.Diagnostics.CodeAnalysis;

using WW.VV.Common.Paths;
using WW.VV.Core.APIs;

namespace WW.VV.Core
{
    /// <summary>
    /// Base type for content layers.
    /// </summary>
    public partial class LayerBase : IDisposable, ILayerBase
    {
        /// <summary>
        /// Path of the layer within the volume.
        /// </summary>
        public CanonicObjectPath? Path { get; protected set; }

        /// <summary>
        /// Container (directory) depth of the layer within the volume (how many directories-deep the layer is).
        /// </summary>
        public uint Depth { get; protected set; }

        /// <summary>
        /// Mount order of this layer within the volume (determines logical relation to other layers).
        /// </summary>
        public uint Order { get; protected set; }
        public bool IsWriteable { get; protected set; }

        private readonly Volume m_Owner;
        private bool disposedValue;

        public ulong ObjectID { get; private set; }

        internal void UpdateID(uint id)
        {
            ObjectID = (((ulong) id) << 32);
        }

        public LayerBase(Volume owner, uint order)
        {
            m_Owner = owner;

            Order = order;
        }
        public virtual void OnBeforeUnmount()
        {
        }

        public Volume Volume => m_Owner;

        protected WW.VV.Common.Configuration.LayerBase m_Configuration;

        public string Name => m_Configuration.Name;

        protected void BaseInitialize(WW.VV.Common.Configuration.LayerBase configuration)
        {
            m_Configuration = configuration;

            Path = CanonicObjectPath.CreatePath(m_Owner.ObjectNameProvider, configuration.LogicalPath);
            Depth = Path?.Depth ?? 0;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="context"></param>
        /// <param name="layerPath"></param>
        /// <param name="accessFlags"></param>
        /// <param name="shareMode"></param>
        /// <param name="openExisting"></param>
        /// <param name="options"></param>
        /// <param name="allowPathCreation">If set, "create" mode can create folders en route to the target.</param>
        /// <param name="queryResult"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        public virtual IVolumeObjectInfo? TryGetVolumeObjectInfo(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX openExisting, VoAccessorOptions options, bool allowPathCreation, out VOIQueryResult queryResult, uint depth)
        {
            throw new NotImplementedException();
        }

        public enum PathCompatibilityResult
        {
            LayerSubPath,
            LayerPrefix,
            Mismatch,
        }

        protected PathCompatibilityResult GetLayerPath(CanonicObjectPath canonicObjectPath, [NotNullWhen(true)] out CanonicObjectPathElement? layerSpecificPath)
        {
            var layerPathHead = Path?.Root;
            var pathHead = canonicObjectPath?.Root;

            while ((layerPathHead != null) && (pathHead != null))
            {
                if (layerPathHead.Content.Equals(pathHead.Content) == false)
                {
                    layerSpecificPath = null;

                    return PathCompatibilityResult.Mismatch;
                }

                layerPathHead = layerPathHead.Next;
                pathHead = pathHead.Next;
            }

            layerSpecificPath = pathHead;

            return (layerPathHead == null) ? PathCompatibilityResult.LayerSubPath : PathCompatibilityResult.LayerPrefix;
        }

        public virtual bool InstantiateFromSource(IoRequestContext context, CanonicObjectPath path, LayerBase derivationContentLayer, uint depth)
        {
            throw new NotImplementedException();
        }

        public virtual IoRequestResult GetEntriesByPath(IoRequestContext ioRequestContext, CanonicObjectPath canonicObjectPath, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos, out bool terminalNode)
        {
            throw new NotImplementedException();
        }

        public virtual SystemErrorCode MoveFileWithHLs(IoRequestContext ioRequestContext, LayerBase layer, IVolumeObjectAccessor sourceAccessor, bool replaceIfExists, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot)
        {
            return SystemErrorCode.NotSupported;
        }
        public virtual SystemErrorCode MoveDirectoryWithHLs(IoRequestContext ioRequestContext, LayerBase layer, IVolumeObjectAccessor sourceAccessor, CanonicObjectPathElement sourcePathPivot, CanonicObjectPathElement targetPathPivot)
        {
            return SystemErrorCode.NotSupported;
        }

        public virtual SystemErrorCode DeleteDirectory(IoRequestContext ioRequestContext, CanonicObjectPathElement path)
        {
            return SystemErrorCode.NotSupported;
        }
        public virtual SystemErrorCode DeleteFile(IoRequestContext ioRequestContext, CanonicObjectPathElement path)
        {
            return SystemErrorCode.NotSupported;
        }
        public virtual SystemErrorCode TryMarkDirectoryForDeletion(IoRequestContext ioRequestContext, CanonicObjectPathElement path, object targetHint)
        {
            return SystemErrorCode.NotSupported;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                }

                disposedValue = true;
            }
        }

        internal void UpdateOrder(uint order)
        {
            Order = order;
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        public virtual void OnBackgroundTasksTick()
        {
        }

        public virtual bool Flush(IoRequestContext context)
        {
            return true;
        }

        public virtual void ReleaseInterLayerLinks(IoRequestContext context)
        {
        }

        public void GetEntryForLayerPrefix(IoRequestContext ioRequestContext, CanonicObjectPath? path, Dictionary<CanonicObjectName, VolumeObjectEnumInfo> infos)
        {
            Volume.EnumerateIdoForPath(ioRequestContext, path, infos);
        }
        
        public CanonicObjectName TryGetMountPathName()
        {
            CanonicObjectPathElement? leaf = Path?.Root;

            while (leaf?.Next != null)
            {
                leaf = leaf.Next;
            }

            return ((leaf?.Content == null) ? CanonicObjectName.Empty : leaf.Content);
        }
    }
}