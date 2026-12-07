using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Keys
{
    public class RuntimeFileNode : RuntimeNodeBase, IP4FileInfo
    {
        // TODO: Should this include a ref back to parent? Does it need to?

        private string m_Path;
        private string m_Version;

        // The interface...
        public RuntimeFileNode(string name, ulong revision, string path, string version)
        {
            m_Name = name;
            Revision = revision;

            m_Path = path;
            m_Version = version;
        }

        private RuntimeFileNode()
        {
        }

        public uint? ID => null;

        public string? KeyPath => m_Path;

        public string? KeyVersion => m_Version;

        public ulong? Length => throw new NotImplementedException();

        public DateTime ChangelistTime => throw new NotImplementedException();

        public DateTime LastWriteTime => throw new NotImplementedException();

        public ulong Revision { get; init; }
        public ulong Changelist => throw new NotImplementedException();

        public bool IsDeleted => throw new NotImplementedException();

        public FileTypeFlags TypeFlags => throw new NotSupportedException();

        public string ParentDepotPath => throw new NotImplementedException();

        internal static RuntimeFileNode FromDescriptor(RuntimeFileNodeDescriptor descriptor)
        {
            return new RuntimeFileNode()
            {
                m_Path = descriptor.Path,
                Revision = descriptor.Revision,
                m_Version = descriptor.Version,
                m_Name = descriptor.Name
            };
        }

        internal RuntimeFileNodeDescriptor ToDescriptor()
        {
            return new RuntimeFileNodeDescriptor()
            {
                Path = m_Path,
                Revision = Revision,
                Version = m_Version,
                Name = Name,
            };
        }
    }
}
