using System.Diagnostics.CodeAnalysis;

namespace WW.VV.Core.Stores
{
    public struct FileBlockKey : IEquatable<FileBlockKey>
    {
        public FileBlockKey(ulong fileID, ulong offset)
        {
            FileID = fileID;
            BlockOffset = offset;
        }

        public ulong FileID { get; init; }
        public ulong BlockOffset { get; init; }

        public bool Equals(FileBlockKey other)
        {
            if ((FileID == other.FileID) == false)
            {
                return false;
            }

            if ((BlockOffset == other.BlockOffset) == false)
            {
                return false;
            }

            return true;
        }

        public override bool Equals([NotNullWhen(true)] object? obj)
        {
            if (obj is FileBlockKey other)
            {
                return Equals(other);
            }

            return false;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(FileID, BlockOffset);
        }

        public override string ToString()
        {
            return $"{FileID}:{BlockOffset:x}";
        }
    }
}
