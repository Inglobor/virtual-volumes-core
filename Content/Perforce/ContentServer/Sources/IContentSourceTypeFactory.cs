using WW.VV.Common.Configuration;

namespace WW.VV.Content.Perforce.ContentServer.Sources
{
    public interface IContentSourceTypeFactory
    {
        Type RegistrationType { get; }
        void CreateSource(IContentSourceBuilder builder, IVolumeContext volumeContext, ContentSourceDescriptorBase configuration, VV.Common.Cache2.IUnbufferedDiskContentCache2? p4ImageCache, bool requireCachedContent);
    }
    public interface IRemoteContentSourceTypeFactory
    {
        Type RegistrationType { get; }
        void CreateSource(IContentSourceBuilder builder, IVolumeContext volumeContext, RemoteContentSourceDescriptorBase configuration);
    }
}