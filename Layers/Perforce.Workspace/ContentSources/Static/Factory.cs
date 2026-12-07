using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common.Configuration;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources;
using WW.VV.Core;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Static
{
    public class ObsoleteFactory : IContentSourceTypeFactory
    {
        public Type RegistrationType => typeof(Configuration.StaticContentSourceDescriptor);

        public void CreateSource(IContentSourceBuilder builder, IVolumeContext volumeContext, ContentSourceDescriptorBase configuration, VV.Common.Cache2.IUnbufferedDiskContentCache2? p4ImageCache, bool requireCachedContent)
        {
            if (configuration is not Configuration.StaticContentSourceDescriptor specificConfiguration)
            {
                throw new NotSupportedException("Configuration type not supported by the factory.");
            }

            new Factory().CreateSource(builder, volumeContext, specificConfiguration.ToLayoutContentSourceDescriptor(), p4ImageCache, requireCachedContent);
        }
    }

    public class Factory : IContentSourceTypeFactory
    {
        public Type RegistrationType => typeof(Configuration.LayoutContentSourceDescriptor);

        public void CreateSource(IContentSourceBuilder builder, IVolumeContext volumeContext, ContentSourceDescriptorBase configuration, VV.Common.Cache2.IUnbufferedDiskContentCache2? p4ImageCache, bool requireCachedContent)
        {
            if (configuration is not Configuration.LayoutContentSourceDescriptor specificConfiguration)
            {
                throw new NotSupportedException("Configuration type not supported by the factory.");
            }

            // TODO: Maybe provide explicit value for "require refresh"?
            Builder.FromDescriptor(volumeContext, specificConfiguration, p4ImageCache, requireCachedContent, false, builder.Logger);
        }
    }
}
