using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common.Paths;
using WW.VV.Core;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.Static
{
    /// <summary>
    /// Implements read-only layer providing static content.
    /// </summary>
    public class Layer : WW.VV.Core.LayerBase
    {
        private DirectoryNode m_Root;

        public Layer(Volume owner, uint order) :
            base(owner, order)
        {
        }

        public void Initialize(Configuration configuration)
        {
            base.BaseInitialize(configuration);

            m_Root = new DirectoryNode(this);
            m_Root.InitFromConfiguration(configuration.Content);
        }

        public override IVolumeObjectInfo? TryGetVolumeObjectInfo(IoRequestContext context, CanonicObjectPathElement layerPath, VoAccessFlags accessFlags, VoShareModeX shareMode, VoCreationDispositionX disposition, VoAccessorOptions options, bool allowPathCreation, out VOIQueryResult queryResult, uint depth)
        {
            return m_Root.TryGetAccessor(context, layerPath, accessFlags, shareMode, disposition, options, out queryResult, depth);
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

            return m_Root.GetEntriesByPathIntern(ioRequestContext, layerSpecificPath, infos);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (m_Root != null)
                {
                    m_Root.Dispose();
                    m_Root = null;
                }
            }

            base.Dispose(disposing);
        }
    }
}
