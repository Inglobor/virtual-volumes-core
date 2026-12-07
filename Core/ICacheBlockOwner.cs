namespace WW.VV.Core
{
    public interface ICacheBlockOwner
    {
        ulong FileID { get; }
        ISerializableObject AsSerializable { get; }

        /// <summary>
        /// Instructs the owner to vacate the block synchronously.
        /// </summary>
        void Vacate(IoRequestContext? ioRequestContext, CacheBlock block);
        bool Flush(CacheBlock block);
    }
}
