using WW.VV.Content.Perforce.Api.Managed.Sources;
using WW.VV.Content.Perforce.Api.Managed.Sources.Content.Monolithic;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Static.Monolithic
{
    public class SourceDescriptor
    {
        public string ServerUrl { get; set; }
        public string User { get; set; }
        public string WorkspaceName { get; set; }

        public DirectoryNodeDescriptor? Content { get; set; }
    }
}
