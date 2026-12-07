using WW.VV.Common.Configuration;

namespace WW.VV.Layers.Perforce.Workspace
{
    /// <summary>
    /// Remote information source implementing workspace information provision.
    /// </summary>
    public class WorkspaceInformationSourceDescriptor : RemoteContentSourceDescriptorBase
    {
        public string Server { get; set; }
        public string User { get; set; }
        public string WorkspaceName { get; set; }
    }

}
