
using Perforce.P4;

namespace WW.VV.Content.Perforce.ContentServer.Sources.Proxy.SubTreeKeysAtChangelist
{
    class RuntimeFileNode : RuntimeNodeBase, IP4FileInfo
    {
        // TODO: Should this include a ref back to parent? Does it need to?

        private string m_Path;
        private string m_Version;

        // The interface...
        public RuntimeFileNode(string name, string path, string version)
        {
            m_Name = name;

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

        public ulong Revision => throw new NotImplementedException();
        public ulong Changelist => throw new NotImplementedException();

        public bool IsDeleted => throw new NotImplementedException();

        public FileTypeFlags TypeFlags => throw new NotImplementedException();

        public string ParentDepotPath => throw new NotImplementedException();

        internal static RuntimeFileNode FromDescriptor(RuntimeFileNodeDescriptor descriptor)
        {
            return new RuntimeFileNode()
            {
                m_Path = descriptor.Path,
                m_Version = descriptor.Version,
                m_Name = descriptor.Name
            };
        }

        internal RuntimeFileNodeDescriptor ToDescriptor()
        {
            return new RuntimeFileNodeDescriptor()
            {
                Path = m_Path,
                Version = m_Version,
                Name = Name,
            };
        }
    }
}
