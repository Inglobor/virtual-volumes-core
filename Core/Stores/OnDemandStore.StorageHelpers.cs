namespace WW.VV.Core.Stores;

public partial class OnDemandStore
{
    public static class StorageHelpers
    {
        public static bool Dbg_CheckIsNonZero(Span<byte> buffer)
        {
            foreach (var item in buffer)
            {
                if (item != 0)
                {
                    return true;
                }
            }

            return false;
        }

    }

}
