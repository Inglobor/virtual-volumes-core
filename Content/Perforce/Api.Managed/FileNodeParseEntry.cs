using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;

namespace WW.VV.Content.Perforce.Api.Managed
{
    public class FileNodeParseEntry
    {
        private FileFields m_FieldsSeen = FileFields.None;
        private string? m_DepotPath;
        private string? m_HeadAction;
        private string? m_HeadType;
        private string? m_HeadRev;
        private string? m_HeadChange;
        private string? m_HeadTime;
        private string? m_HeadModTime;
        private string? m_FileSize;

        public bool IsComplete => ((m_FieldsSeen & FileFields.AllFields) == FileFields.AllFields);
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
        public string? HeadAction
        {
            get { return m_HeadAction; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_HeadAction = value;
                m_FieldsSeen |= FileFields.HeadAction;
            }
        }
        public string? HeadType
        {
            get { return m_HeadType; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_HeadType = value;
                m_FieldsSeen |= FileFields.HeadType;
            }
        }
        public string? HeadRev
        {
            get { return m_HeadRev; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_HeadRev = value;
                m_FieldsSeen |= FileFields.HeadRev;
            }
        }
        public string? HeadChange
        {
            get { return m_HeadChange; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_HeadChange = value;
                m_FieldsSeen |= FileFields.HeadChange;
            }
        }
        public string? HeadTime
        {
            get { return m_HeadTime; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_HeadTime = value;
                m_FieldsSeen |= FileFields.HeadTime;
            }
        }
        public string? HeadModTime
        {
            get { return m_HeadModTime; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_HeadModTime = value;
                m_FieldsSeen |= FileFields.HeadModTime;
            }
        }
        public string? FileSize
        {
            get { return m_FileSize; }
            set
            {
                if (value == null)
                {
                    throw new InvalidOperationException();
                }

                m_FileSize = value;
                m_FieldsSeen |= FileFields.FileSize;
            }
        }

        public FileNodeEntry? ToFileNodeEntry()
        {
            if ((m_FieldsSeen & FileFields.HeadAction) != FileFields.HeadAction)
            {
                return null;
            }

            if (ToChangeType(out ChangeType change) == false)
            {
                return null;
            }

            FileTypeFlags sizeType;
            ulong fileSize;

            if (change == ChangeType.Delete)
            {
                if (m_FieldsSeen != FileFields.AllDeletedFileFields)
                {
                    return null;
                }

                // TODO: This is more of "known size" than type
                sizeType = FileTypeFlags.Binary;
                fileSize = 0;
            }
            else
            {
                if (m_FieldsSeen != FileFields.AllFields)
                {
                    return null;
                }

                if (ToSizeInfoType2(out sizeType) == false)
                {
                    return null;
                }

                if (ulong.TryParse(m_FileSize, out fileSize) == false)
                {
                    return null;
                }
            }

            if (ulong.TryParse(m_HeadRev, out ulong fileRevision) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadChange, out ulong changelist) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadTime, out ulong changelistTime) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadModTime, out ulong fileChangeTime) == false)
            {
                return null;
            }

            return new FileNodeEntry(m_DepotPath!, change, sizeType, fileSize, fileRevision, changelist, changelistTime, fileChangeTime);
        }

        public NamedFileNodeEntry? ToFileNodeEntryN()
        {
            if ((m_FieldsSeen & FileFields.HeadAction) != FileFields.HeadAction)
            {
                return null;
            }

            if (ToChangeType(out ChangeType change) == false)
            {
                return null;
            }

            FileTypeFlags sizeType;
            ulong fileSize;

            if (change == ChangeType.Delete)
            {
                if (m_FieldsSeen != FileFields.AllDeletedFileFields)
                {
                    return null;
                }

                // TODO: This is more of "known size" than type
                sizeType = FileTypeFlags.Binary;
                fileSize = 0;
            }
            else
            {
                if (m_FieldsSeen != FileFields.AllFields)
                {
                    return null;
                }

                if (ToSizeInfoType2(out sizeType) == false)
                {
                    return null;
                }

                if (ulong.TryParse(m_FileSize, out fileSize) == false)
                {
                    return null;
                }
            }

            if (ulong.TryParse(m_HeadRev, out ulong fileRevision) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadChange, out ulong changelist) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadTime, out ulong changelistTime) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadModTime, out ulong fileChangeTime) == false)
            {
                return null;
            }

            return new NamedFileNodeEntry(m_DepotPath!, null, change, sizeType, fileSize, fileRevision, changelist, changelistTime, fileChangeTime);
        }

        public FileNodeEntry2? ToFileNodeEntry2()
        {
            if (m_FieldsSeen.HasFlag(FileFields.HeadAction) == false)
            {
                return null;
            }

            if (ToChangeType(out ChangeType change) == false)
            {
                return null;
            }

            FileTypeFlags sizeType;
            ulong fileSize;

            if (change == ChangeType.Delete)
            {
                if ((m_FieldsSeen & FileFields.AllDeletedFileFields) != FileFields.AllDeletedFileFields)
                {
                    return null;
                }

                // TODO: This is more of "known size" than type
                sizeType = FileTypeFlags.Binary;
                fileSize = 0;
            }
            else
            {
                if (m_FieldsSeen != FileFields.AllFields)
                {
                    return null;
                }

                if (ToSizeInfoType2(out sizeType) == false)
                {
                    return null;
                }

                if (ulong.TryParse(m_FileSize, out fileSize) == false)
                {
                    return null;
                }
            }

            if (ulong.TryParse(m_HeadRev, out ulong fileRevision) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadChange, out ulong changelist) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadTime, out ulong changelistTime) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadModTime, out ulong fileChangeTime) == false)
            {
                return null;
            }

            return new FileNodeEntry2(m_DepotPath!, change, sizeType, fileSize, fileRevision, changelist, changelistTime, fileChangeTime);
        }
        public FileNodeEntry2? ToFileNodeEntry3()
        {
            ulong fileSize;

            if (ulong.TryParse(m_FileSize, out fileSize) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadRev, out ulong fileRevision) == false)
            {
                return null;
            }

            return new FileNodeEntry2(m_DepotPath!, ChangeType.Unknown, FileTypeFlags.Binary, fileSize, fileRevision, 0, 0, 0);
        }
        public FileNodeEntry2? ToShelveFileNodeEntry()
        {
            if (m_FieldsSeen.HasFlag(FileFields.HeadAction) == false)
            {
                return null;
            }

            if (ToChangeType(out ChangeType change) == false)
            {
                return null;
            }

            FileTypeFlags sizeType;
            ulong fileSize;

            if (change == ChangeType.Delete)
            {
                if ((m_FieldsSeen & FileFields.AllDeletedFileFields) != FileFields.AllDeletedFileFields)
                {
                    return null;
                }

                // TODO: This is more of "known size" than type
                sizeType = FileTypeFlags.Binary;
                fileSize = 0;
            }
            else
            {
                if (m_FieldsSeen != FileFields.AllFields)
                {
                    return null;
                }

                if (ToSizeInfoType2(out sizeType) == false)
                {
                    return null;
                }

                // Not expecting file size information for shelve files
                // fileSize = 0;

                if (ulong.TryParse(m_FileSize, out fileSize) == false)
                {
                    return null;
                }
            }

            if (ulong.TryParse(m_HeadRev, out ulong fileRevision) == false)
            {
                if (m_HeadRev != "none")
                {
                    return null;
                }
                else
                {
                    fileRevision = 0;
                }
            }

            if (ulong.TryParse(m_HeadChange, out ulong changelist) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadTime, out ulong changelistTime) == false)
            {
                return null;
            }

            if (ulong.TryParse(m_HeadModTime, out ulong fileChangeTime) == false)
            {
                return null;
            }

            return new FileNodeEntry2("//" + m_DepotPath!, change, sizeType, fileSize, fileRevision, changelist, changelistTime, fileChangeTime);
        }

        private bool ToSizeInfoType(out SizeInfoType sizeType)
        {
            return ToSizeInfoType(m_HeadType, out sizeType);
        }

        public static bool ToSizeInfoType(string source, out SizeInfoType sizeType)
        {
            if (source!.StartsWith("text"))
            {
                sizeType = SizeInfoType.Text;

                return true;
            }
            else if (source!.StartsWith("unicode"))
            {
                sizeType = SizeInfoType.Binary;

                return true;
            }
            else if (source!.StartsWith("binary"))
            {
                sizeType = SizeInfoType.Binary;

                return true;
            }
            else if (source!.StartsWith("utf"))
            {
                sizeType = SizeInfoType.Text;

                return true;
            }

            sizeType = SizeInfoType.Binary;

            return true;
        }

        private bool ToSizeInfoType2(out FileTypeFlags sizeType)
        {
            return ToSizeInfoType2(m_HeadType.AsSpan(), out sizeType);
        }
        public static bool ToSizeInfoType2(ReadOnlySpan<char> data, out FileTypeFlags sizeType)
        {
            sizeType = FileTypeFlags.Unicode;

            // File types are as follows:
            // - types:
            //   - text
            //   - binary
            //   - symlink
            //   - apple
            //   - resource
            //   - unicode
            //   - utf16
            //   - utf8
            // Flags are optional and added after "+" sign which itself is only added if there are flags
            // - additive flags (workspace storage flags):
            //   - m (local mod times)
            //   - w (always writeable)
            //   - x (exec bit)
            //   - k or ko (exclusive - RCS keyword expansion)
            //   - l (exclusive checkout)
            // - storage flags (exclusive)
            //   - C (compress - binary default)
            //   - D (delta - text default)
            //   - F (full file)
            // - storage flags (additive)
            //   - S# (maximum number of revisions to store; 1-10 and powers of 2 up to 512)
            // - example:
            //   - text+FkolS7mwx

            if (data.StartsWith("text".AsSpan()))
            {
                sizeType = FileTypeFlags.Text;
            }
            else if (data.StartsWith("binary".AsSpan()))
            {
                sizeType = FileTypeFlags.Binary;
            }
            else if (data.StartsWith("symlink".AsSpan()))
            {
                sizeType = FileTypeFlags.Symlink;
            }
            else if (data.StartsWith("apple".AsSpan()))
            {
                sizeType = FileTypeFlags.Apple;
            }
            else if (data.StartsWith("resource".AsSpan()))
            {
                sizeType = FileTypeFlags.Resource;
            }
            else if (data.StartsWith("unicode".AsSpan()))
            {
                sizeType = FileTypeFlags.Unicode;
            }
            else if (data.StartsWith("utf8".AsSpan()))
            {
                sizeType = FileTypeFlags.Utf8;
            }
            else if (data.StartsWith("utf16".AsSpan()))
            {
                sizeType = FileTypeFlags.Utf16;
            }
            else
            {
                sizeType = FileTypeFlags.Undefined;

                return false;
            }

            int separatorOffset = data.IndexOf('+');

            if (separatorOffset != -1)
            {
                ReadOnlySpan<char> subData = data.Slice(separatorOffset + 1);

                // Interpretation flags
                if (subData.Contains('m'))
                {
                    sizeType = (sizeType | FileTypeFlags.LocalModTime);
                }

                if (subData.Contains('w'))
                {
                    sizeType = (sizeType | FileTypeFlags.Writeable);
                }

                if (subData.Contains('x'))
                {
                    sizeType = (sizeType | FileTypeFlags.Executable);
                }

                if (subData.Contains('l'))
                {
                    sizeType = (sizeType | FileTypeFlags.Exclusive);
                }

                if (subData.Contains("ko", StringComparison.Ordinal))
                {
                    sizeType = (sizeType | FileTypeFlags.LimitedExpandRCSs);
                }
                else if (subData.Contains('k'))
                {
                    sizeType = (sizeType | FileTypeFlags.ExpandRCSs);
                }

                // - storage flags (exclusive)
                //   - C (compress - binary default)
                //   - D (delta - text default)
                //   - F (full file)
                if (subData.Contains('C'))
                {
                    sizeType = (sizeType | FileTypeFlags.Compress);
                }
                else if (subData.Contains('D'))
                {
                    sizeType = (sizeType | FileTypeFlags.Delta);
                }
                else if (subData.Contains('F'))
                {
                    sizeType = (sizeType | FileTypeFlags.Full);
                }

                // - storage flags (additive)
                //   - S# (maximum number of revisions to store; 1-10 and powers of 2 up to 512)

                // Not relevant/important at the moment
            }

            return true;
        }

        private bool ToChangeType(out ChangeType change)
        {
            return ToChangeType(m_HeadAction, out change);
        }

        public static bool ToChangeType(string source, out ChangeType change)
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

        public override string ToString()
        {
            return this.m_DepotPath ?? String.Empty;
        }
    }
}
