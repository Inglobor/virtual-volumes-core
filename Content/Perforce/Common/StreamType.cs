using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Common
{
    public enum StreamType
    {
        Physical,
        Virtual,
    }

    public class DirNodeEntry
    {
        public DirNodeEntry(string streamPath, string? depotPath = null)
        {
            Name = streamPath[(streamPath.LastIndexOf('/') + 1)..];
            DepotPath = String.Equals(depotPath, streamPath, StringComparison.Ordinal) ? null : depotPath;
        }

        public string? Name { get; init; }
        public string? DepotPath { get; init; }
    }

    public class FileNodeEntry
    {
        public FileNodeEntry(string depotPath, ChangeType change, FileTypeFlags sizeType, ulong fileSize, ulong fileRevision, ulong changelist, ulong changelistTime, ulong fileChangeTime)
        {
            DepotPath = depotPath;
            Change = change;
            TypeFlags = sizeType;
            FileSize = fileSize;
            FileRevision = fileRevision;
            Changelist = changelist;
            ChangelistTime = changelistTime;
            FileChangeTime = fileChangeTime;
        }
        public string DepotPath { get; }
        public ChangeType Change { get; }
        public FileTypeFlags TypeFlags { get; }
        public ulong FileSize { get; }
        public ulong FileRevision { get; }
        public ulong Changelist { get; }
        public ulong ChangelistTime { get; }
        public ulong FileChangeTime { get; }
    }

    public class NamedFileNodeEntry: FileNodeEntry
    {
        public NamedFileNodeEntry(string depotPath, string name, ChangeType change, FileTypeFlags sizeType, ulong fileSize, ulong fileRevision, ulong changelist, ulong changelistTime, ulong fileChangeTime):
            base(depotPath, change, sizeType, fileSize, fileRevision, changelist, changelistTime, fileChangeTime)
        {
            m_NameBackingField = name;
            Name = m_NameBackingField.AsMemory();
        }

        private string? m_NameBackingField;

        public ReadOnlyMemory<char> Name { get; }
    }
}
