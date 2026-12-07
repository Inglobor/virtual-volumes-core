namespace WW.VV.Core
{
    public class DbgCacheBlockOwner : ICacheBlockOwner
    {
        public ulong FileID => 0;

        public bool Flush(CacheBlock block)
        {
            return true;
        }

        public void Vacate(IoRequestContext? ioRequestContext, CacheBlock block)
        {
        }

        public ISerializableObject AsSerializable => throw new InvalidOperationException();
    }
}
