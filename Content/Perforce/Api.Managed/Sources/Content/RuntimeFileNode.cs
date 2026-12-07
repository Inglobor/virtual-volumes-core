using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed.Sources.Content
{
    class RuntimeFileNode : RuntimeNodeBase, IP4FileInfo
    {
        private CanonicObjectName m_Name;

        public override CanonicObjectName Name3 => m_Name;

        public override string Name => m_Name.Original.Name;
        public override ReadOnlyMemory<char> Name2 => m_Name.Original.Name.AsMemory();

        private ulong m_Length;
        private FileTypeFlags m_TypeFlags;
        private ulong m_FileRevision;
        private ulong m_Changelist;

        private string? m_ParentDepotPath;

        // The interface...
        public RuntimeFileNode(CanonicObjectName name, FileTypeFlags sizeType, ulong length, DateTime changelistTime, DateTime fileTime, ulong fileRevision, ulong changelist, string parentDepotPath, string? digest = null, bool isDeleted = false)
        {
            m_Name = name;
            m_Length = length;
            m_TypeFlags = sizeType;

            ChangelistTime = changelistTime;
            LastWriteTime = fileTime;
            m_FileRevision = fileRevision;
            m_Changelist = changelist;

            m_ParentDepotPath = parentDepotPath;
        }

        private RuntimeFileNode()
        {
        }

        public uint? ID => null;
        public ulong? Length => Platform_GetFileLength();
        public FileTypeFlags TypeFlags => m_TypeFlags;

        /// <summary>
        /// Parental part of file's actual depot path.
        /// </summary>
        public string ParentDepotPath => m_ParentDepotPath;

        private ulong? Platform_GetFileLength()
        {
            // TODO: It's not this simple maybe? Cases such as UTF file type _may_ add BOM on top of regular size.
            return m_TypeFlags.IsTextual() ? null : m_Length;
        }

        public DateTime ChangelistTime { get; private set; }
        public DateTime LastWriteTime { get; private set; }
        public ulong Revision => m_FileRevision;
        public ulong Changelist => m_Changelist;

        public bool IsDeleted => false;

        public string? KeyPath => throw new NotImplementedException();

        public string? KeyVersion => throw new NotImplementedException();

        internal static RuntimeFileNode FromDescriptor(ICanonicObjectNameBuilder objectNameBuilder, FileNodeDescriptor descriptor)
        {
            return new RuntimeFileNode()
            {
                m_Length = descriptor.Length,
                m_TypeFlags = descriptor.TypeFlags,
                m_FileRevision = descriptor.FileRevision,
                m_Changelist = descriptor.Changelist,
                m_Name = objectNameBuilder.GetCanonicName(descriptor.Name),
                ChangelistTime = new DateTime(descriptor.ChangelistTimeInSeconds * TimeSpan.TicksPerSecond),
                LastWriteTime = new DateTime(descriptor.LastWriteTimeInSeconds * TimeSpan.TicksPerSecond),
                m_ParentDepotPath = descriptor.ParentDepotPath
            };
        }

        internal FileNodeDescriptor ToDescriptor()
        {
            return new FileNodeDescriptor()
            {
                Length = m_Length,
                TypeFlags = m_TypeFlags,
                FileRevision = m_FileRevision,
                Changelist = m_Changelist,
                Name = Name,
                ChangelistTimeInSeconds = ChangelistTime.Ticks / TimeSpan.TicksPerSecond,
                LastWriteTimeInSeconds = LastWriteTime.Ticks / TimeSpan.TicksPerSecond,
                ParentDepotPath = m_ParentDepotPath,
            };
        }
    }
}
