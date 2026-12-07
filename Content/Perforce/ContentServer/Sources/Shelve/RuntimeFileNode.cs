namespace WW.VV.Content.Perforce.ContentServer.Sources.Shelve
{
    class RuntimeFileNode : RuntimeNodeBase, IP4FileInfo
    {
        // TODO: Should this include a ref back to parent? Does it need to?

        private ulong? m_Length;
        private ulong m_FileRevision;
        private ulong m_Changelist;

        private bool m_IsDeleted;

        public bool IsDeleted => m_IsDeleted;

        private string m_Digest;
        private FileTypeFlags m_TypeFlags;

        public string ParentDepotPath { get; set; }

        // The interface...
        public RuntimeFileNode(string name, FileTypeFlags sizeType, ulong length, DateTime changelistTime, ulong fileRevision, ulong changelist, string digest, string depotPathPrefix, bool isDeleted = false)
        {
            m_Name = name;
            m_Length = ((sizeType.IsTextual() == false) || (length == 0)) ? length : null;

            ChangelistTime = changelistTime;
            m_FileRevision = fileRevision;
            m_Changelist = changelist;

            m_IsDeleted = isDeleted;
            m_TypeFlags = sizeType;

            ParentDepotPath = depotPathPrefix;
            m_Digest = digest;
        }

        private RuntimeFileNode()
        {
        }

        public uint? ID => null;
        public ulong? Length => m_Length;

        public DateTime ChangelistTime { get; private set; }
        public DateTime LastWriteTime => ChangelistTime;
        public ulong Revision => m_FileRevision;
        public ulong Changelist => m_Changelist;

        public string Digest => m_Digest;
        public FileTypeFlags TypeFlags => m_TypeFlags;

        public string? KeyPath => throw new NotImplementedException();

        public string? KeyVersion => throw new NotImplementedException();

        internal static RuntimeFileNode FromDescriptor(FileNodeDescriptor descriptor)
        {
            return new RuntimeFileNode()
            {
                m_Length = descriptor.Length,
                m_FileRevision = descriptor.FileRevision,
                m_Changelist = descriptor.Changelist,
                m_Name = descriptor.Name,
                ChangelistTime = new DateTime(descriptor.ChangelistTimeTicks),
                m_Digest = descriptor.Digest,
                m_TypeFlags = descriptor.TypeFlags,
                ParentDepotPath = descriptor.DepotPathPrefix,
            };
        }

        internal FileNodeDescriptor ToDescriptor()
        {
            return new FileNodeDescriptor()
            {
                Length = m_Length,
                FileRevision = m_FileRevision,
                Changelist = m_Changelist,
                Name = Name,
                ChangelistTimeTicks = ChangelistTime.Ticks,
                Digest = m_Digest,
                TypeFlags = m_TypeFlags,
                DepotPathPrefix = ParentDepotPath
            };
        }
    }
}
