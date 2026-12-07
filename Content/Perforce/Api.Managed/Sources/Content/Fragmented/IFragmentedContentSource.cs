using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content.Fragmented
{
    public interface IFragmentedContentSource
    {
        RuntimeDirectoryNode GetFragment(ITmpCsRequestContext context, uint fragmentId);
    }
}
