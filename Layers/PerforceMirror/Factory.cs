using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;

namespace WW.VV.Layers.PerforceMirror
{
    public class Factory : ILayerTypeFactory
    {
        public Type RegistrationType => typeof(Configuration);

        public LayerBase CreateLayer(ILayerBuilder builder, Volume owner, Common.Configuration.LayerBase layerConfiguration)
        {
            Configuration? specificConfiguration = layerConfiguration as Configuration;

            if (specificConfiguration == null)
            {
                throw new NotSupportedException("Configuration type not supported by the factory.");
            }

            return WW.VV.Layers.PerforceMirror.Layer.CreateLayer(owner, specificConfiguration, builder.P4ContentServer);
        }
    }
}
