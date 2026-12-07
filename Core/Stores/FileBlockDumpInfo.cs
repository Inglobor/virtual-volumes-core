namespace WW.VV.Core.Stores
{
    public class FileBlockDumpInfo: IEquatable<FileBlockDumpInfo>
    {
        public FileBlockDumpInfo(ulong offset)
        {
            FrameStreamBlockOffset = offset;
        }

        public ulong FrameStreamBlockOffset { get; set; }

        public bool Equals(FileBlockDumpInfo? other)
        {
            if (other == null)
            {
                return false;
            }

            if (FrameStreamBlockOffset.Equals(other.FrameStreamBlockOffset) == false)
            {
                return false;
            }

            return true;
        }
    }
}
