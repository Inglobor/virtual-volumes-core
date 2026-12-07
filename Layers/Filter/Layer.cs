using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading.Tasks;

using WW.Common.PathExpressions;
using WW.VV.Common;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.APIs;

namespace WW.VV.Layers.Filter
{
    /// <summary>
    /// Implements read-only layer providing static content.
    /// </summary>
    public class Layer: WW.VV.Core.LayerBase
    {
        private DirectoryNode m_Root;

        class ServerContextFactory : ISubContextFactory
        {
            public ServerContextFactory()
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

        public Layer(Volume owner, uint order) :
            base(owner, order)
        {
            m_LayerRequestSubContextIndex = owner.RegisterFactory(new ServerContextFactory());
        }

        protected Configuration TypedConfiguration => (m_Configuration as Configuration);

        public void Initialize(Configuration configuration)
        {
            base.BaseInitialize(configuration);

            m_Root = new DirectoryNode(this, TypedConfiguration.Content);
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

            return m_Root.GetEntriesByPathIntern(ioRequestContext, layerSpecificPath, infos, out terminalNode);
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

        internal const ulong LocalIdTag = 0xf000000000000000;

        protected uint m_NextLocalObjectID = 1;

        internal uint GetNextLocalObjectID()
        {
            return Interlocked.Increment(ref m_NextLocalObjectID);
        }

        public static LayerBase CreateLayer(Volume owner, Configuration layerConfiguration)
        {
            var layer = new WW.VV.Layers.Filter.Layer(owner, 0);

            layer.Initialize(layerConfiguration);

            return layer;
        }

        public override bool Flush(IoRequestContext ioRequestContext)
        {
            m_Root?.Finalize0(ioRequestContext);

            return true;
        }
    }
}
