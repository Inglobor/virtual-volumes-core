using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Layers.Perforce.Workspace.ContentSources.Sizes
{
    class RuntimeFileNode : RuntimeNodeBase, IP4FileInfo
    {
        private readonly CanonicObjectName m_Name;

        public override CanonicObjectName Name3 => m_Name;

        public override string Name => m_Name.Original.Name;
        public override ReadOnlyMemory<char> Name2 => m_Name.Original.Name.AsMemory();

        private readonly ulong m_Length;
        private readonly ulong m_FileRevision;

        public string ParentDepotPath => throw new NotSupportedException();

        public RuntimeFileNode(CanonicObjectName name, ulong length, ulong fileRevision)
        {
            m_Name = name;
            m_Length = length;
            m_FileRevision = fileRevision;
        }

        public uint? ID => null;
        public ulong? Length => m_Length;

        public DateTime ChangelistTime => throw new NotImplementedException();
        public DateTime LastWriteTime => throw new NotImplementedException();
        public ulong Revision => m_FileRevision;
        public ulong Changelist => throw new NotImplementedException();

        public bool IsDeleted => false;

        public FileTypeFlags TypeFlags => throw new NotSupportedException();
        public string? KeyPath => throw new NotImplementedException();

        public string? KeyVersion => throw new NotImplementedException();

        internal static RuntimeFileNode FromDescriptor(ICanonicObjectNameBuilder builder, RuntimeFileNodeDescriptor descriptor)
        {
            return new RuntimeFileNode(builder.GetCanonicName(descriptor.Name), descriptor.Length, descriptor.FileRevision);
        }

        internal RuntimeFileNodeDescriptor ToDescriptor()
        {
            return new RuntimeFileNodeDescriptor()
            {
                Length = m_Length,
                FileRevision = m_FileRevision,
                Name = Name,
            };
        }
    }
}
