using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    class WorkspaceFileNodeParseEntry
    {
        private FileFields m_FieldsSeen = FileFields.None;
        private string? m_DepotPath;
        private string? m_LogicalPath;
        private ChangeType m_HeadAction;
        private FileTypeFlags m_HeadType;
        private ulong m_HeadRev;
        private ulong m_HeadChange;
        private ulong m_HeadTime;
        private ulong m_HeadModTime;
        private ulong m_FileSize;

        public string? DepotFile
        {
            get { return m_DepotPath; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_DepotPath = value;
                m_FieldsSeen |= FileFields.DepotFile;
            }
        }
        public string? LogicalFile
        {
            get { return m_LogicalPath; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_LogicalPath = value;
                m_FieldsSeen |= FileFields.LogicalPath;
            }
        }

        public FileNodeEntry2? ToFileNodeEntry2()
        {
            if ((m_FieldsSeen & FileFields.HeadAction) != FileFields.HeadAction)
            {
                return null;
            }

            ChangeType change = m_HeadAction;

            FileTypeFlags sizeType;
            ulong fileSize;

            if (change == ChangeType.Delete)
            {
                if ((m_FieldsSeen & FileFields.AllDeletedWorkspaceFileFields) != FileFields.AllDeletedWorkspaceFileFields)
                {
                    return null;
                }

                // TODO: This is more of "known size" than type
                sizeType = FileTypeFlags.Binary;
                fileSize = 0;
            }
            else
            {
                if (m_FieldsSeen != FileFields.AllWorkspaceFileFields)
                {
                    return null;
                }

                sizeType = m_HeadType;
                fileSize = m_FileSize;
            }

            return new FileNodeEntry2(m_DepotPath!, change, sizeType, fileSize, m_HeadRev, m_HeadChange, m_HeadTime, m_HeadModTime);
        }

        public static bool ToSizeInfoType(ReadOnlySpan<char> source, out SizeInfoType sizeType)
        {
            if (source.StartsWith("text"))
            {
                sizeType = SizeInfoType.Text;

                return true;
            }
            else if (source.StartsWith("unicode"))
            {
                sizeType = SizeInfoType.Binary;

                return true;
            }
            else if (source.StartsWith("binary"))
            {
                sizeType = SizeInfoType.Binary;

                return true;
            }
            else if (source.StartsWith("utf"))
            {
                sizeType = SizeInfoType.Text;

                return true;
            }

            sizeType = SizeInfoType.Binary;

            return true;
        }

        public static bool ToChangeType(ReadOnlySpan<char> source, out ChangeType change)
        {
            switch (source)
            {
                case "add":
                case "branch":
                case "move/add":
                    change = ChangeType.Add;

                    return true;

                case "integrate":
                case "edit":
                    change = ChangeType.Update;

                    return true;

                case "delete":
                case "move/delete":
                    change = ChangeType.Delete;

                    return true;

                default:
                    change = ChangeType.Unknown;

                    return false;
            }
        }

        internal void ParseHeadAction(ReadOnlySpan<char> source)
        {
            if (ToChangeType(source, out ChangeType change))
            {
                m_FieldsSeen |= FileFields.HeadAction;
                m_HeadAction = change;
            }
        }

        internal void ParseHeadType(ReadOnlySpan<char> source)
        {
            if (FileNodeParseEntry.ToSizeInfoType2(source, out FileTypeFlags type))
            {
                m_FieldsSeen |= FileFields.HeadType;
                m_HeadType = type;
            }
        }

        internal void ParseHeadRev(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out m_HeadRev))
            {
                m_FieldsSeen |= FileFields.HeadRev;
            }
        }

        internal void ParseHeadChange(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out m_HeadChange))
            {
                m_FieldsSeen |= FileFields.HeadChange;
            }
        }

        internal void ParseHeadTime(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out m_HeadTime))
            {
                m_FieldsSeen |= FileFields.HeadTime;
            }
        }

        internal void ParseHeadModTime(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out m_HeadModTime))
            {
                m_FieldsSeen |= FileFields.HeadModTime;
            }
        }

        internal void ParseFileSize(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out m_FileSize))
            {
                m_FieldsSeen |= FileFields.FileSize;
            }
        }
    }
}
