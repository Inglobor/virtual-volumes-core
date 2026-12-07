using System.Diagnostics;

using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    class FileRecordBuilder
    {
        public FileFields FieldsSeen { get; internal set; } = FileFields.None;

        public ChangeType ChangeType { get; internal set; }
        public FileTypeFlags SizeType { get; internal set; }
        public ulong Revision { get; internal set; }
        public ulong ChangeList { get; internal set; }
        public ulong FileTime { get; internal set; }
        public ulong FileModTime { get; internal set; }
        public ulong FileSize { get; internal set; }

        private string? m_DepotPath;

        public string? DepotPath
        {
            get { return m_DepotPath; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_DepotPath = value;
                FieldsSeen |= FileFields.DepotFile;
            }
        }

        private string? m_LogicalPath;

        public string? LogicalPath
        {
            get { return m_LogicalPath; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_LogicalPath = value;
                FieldsSeen |= FileFields.LogicalPath;
            }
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
                FieldsSeen |= FileFields.HeadAction;
                ChangeType = change;
            }
        }

        internal void ParseHeadType(ReadOnlySpan<char> source)
        {
            if (FileNodeParseEntry.ToSizeInfoType2(source, out FileTypeFlags type))
            {
                FieldsSeen |= FileFields.HeadType;
                SizeType = type;
            }
        }

        internal void ParseHeadRev(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out ulong headRev))
            {
                Revision = headRev;
                FieldsSeen |= FileFields.HeadRev;
            }
        }

        internal void ParseHeadChange(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out ulong headChange))
            {
                ChangeList = headChange;
                FieldsSeen |= FileFields.HeadChange;
            }
        }

        internal void ParseHeadTime(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out ulong headTime))
            {
                FileTime = headTime;
                FieldsSeen |= FileFields.HeadTime;
            }
        }

        internal void ParseHeadModTime(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out ulong headModTime))
            {
                FileModTime = headModTime;
                FieldsSeen |= FileFields.HeadModTime;
            }
        }

        internal void ParseFileSize(ReadOnlySpan<char> source)
        {
            if (ulong.TryParse(source, out ulong fileSize))
            {
                FileSize = fileSize;
                FieldsSeen |= FileFields.FileSize;
            }
        }

        public void Reset()
        {
            FieldsSeen = FileFields.None;
        }
    }

    static class FileRecordBuilderExtensions
    {
        /// <summary>
        /// Builds workspace node from builder content.
        /// </summary>
        /// <remarks>
        /// Workspace files expect `DepotFile | HeadAction | HeadType | HeadRev | HeadChange | HeadTime | HeadModTime | FileSize | LogicalPath` fields.
        /// </remarks>
        public static WorkspaceFileNode? ToWorkspaceFileRecord(this FileRecordBuilder builder)
        {
            FileFields expectedDeletedFileFields = FileFields.DepotFile | FileFields.HeadAction | FileFields.HeadType | FileFields.HeadRev | FileFields.HeadChange | FileFields.HeadTime | FileFields.HeadModTime | FileFields.LogicalPath;
            FileFields expectedExistingFileFields = expectedDeletedFileFields | FileFields.FileSize;

            if ((builder.FieldsSeen & FileFields.HeadAction) != FileFields.HeadAction)
            {
                return null;
            }

            if (builder.ChangeType == ChangeType.Delete)
            {
                if ((builder.FieldsSeen & expectedDeletedFileFields) != expectedDeletedFileFields)
                {
                    return null;
                }

                if (builder.DepotPath == null)
                {
                    throw new InvalidProgramException();
                }

                if (builder.LogicalPath == null)
                {
                    throw new InvalidProgramException();
                }

                return new WorkspaceFileNode(builder.LogicalPath, builder.DepotPath, builder.ChangeType, FileTypeFlags.Binary, 0, builder.Revision, builder.ChangeList, builder.FileTime, builder.FileModTime);
            }
            else
            {
                if ((builder.FieldsSeen & expectedExistingFileFields) != expectedExistingFileFields)
                {
                    return null;
                }

                if (builder.DepotPath == null)
                {
                    throw new InvalidProgramException();
                }

                if (builder.LogicalPath == null)
                {
                    throw new InvalidProgramException();
                }

                return new WorkspaceFileNode(builder.LogicalPath, builder.DepotPath, builder.ChangeType, builder.SizeType, builder.FileSize, builder.Revision, builder.ChangeList, builder.FileTime, builder.FileModTime);
            }
        }
    }
}
