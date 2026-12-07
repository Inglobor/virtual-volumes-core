using System.Xml.Linq;

using WW.VV.Common.Paths;

namespace WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist
{
    class RuntimeFileNode : RuntimeNodeBase, IP4FileInfo, IDescribableRuntimeFileNode
    {
        private CanonicObjectName m_Name;

        public override CanonicObjectName Name3 => m_Name;

        public override string Name => m_Name.Original.Name;
        public override ReadOnlyMemory<char> Name2 => m_Name.Original.Name.AsMemory();

        private ulong m_Length;
        private bool m_IsSubjectToLineEndTreatment => m_TypeFlags.IsTextual();
        private FileTypeFlags m_TypeFlags;
        private ulong m_FileRevision;
        private ulong m_Changelist;

        public string ParentDepotPath => throw new NotSupportedException();

        // The interface...
        public RuntimeFileNode(CanonicObjectName name, FileTypeFlags sizeType, ulong length, DateTime changelistTime, DateTime fileTime, ulong fileRevision, ulong changelist)
        {
            m_Name = name;
            m_Length = length;
            m_TypeFlags = sizeType;

            ChangelistTime = changelistTime;
            LastWriteTime = fileTime;
            m_FileRevision = fileRevision;
            m_Changelist = changelist;
        }

        private RuntimeFileNode()
        {
        }

        public uint? ID => null;
        public ulong? Length => Platform_GetFileLength();

        private ulong? Platform_GetFileLength()
        {
            // TODO: It's not this simple, cases such as UTF file type _may_ add BOM on top of regular size.
            return m_TypeFlags.IsTextual() ? null : m_Length;
        }

        public DateTime ChangelistTime { get; private set; }
        public DateTime LastWriteTime { get; private set; }
        public ulong Revision => m_FileRevision;
        public ulong Changelist => m_Changelist;

        public bool IsDeleted => false;

        public FileTypeFlags TypeFlags => m_TypeFlags;
        public string? KeyPath => throw new NotImplementedException();

        public string? KeyVersion => throw new NotImplementedException();

        internal static RuntimeFileNode FromDescriptor(ICanonicObjectNameBuilder builder, RuntimeFileNodeDescriptor descriptor)
        {
            return new RuntimeFileNode()
            {
                // TODO: Make sure I use _better_ type here
                m_Length = descriptor.Length.Value,
                m_FileRevision = descriptor.FileRevision,
                m_Changelist = descriptor.Changelist,
                m_Name = builder.GetCanonicName(descriptor.Name),
                ChangelistTime = new DateTime(descriptor.ChangelistTimeTicks),
                m_TypeFlags = descriptor.TypeFlags

                // TODO Write time?
            };
        }

        public RuntimeFileNodeDescriptor ToDescriptor()
        {
            return new RuntimeFileNodeDescriptor()
            {
                Length = m_Length,
                FileRevision = m_FileRevision,
                Changelist = m_Changelist,
                Name = Name,
                ChangelistTimeTicks = ChangelistTime.Ticks,
                TypeFlags = m_TypeFlags
            };
        }
    }
}
