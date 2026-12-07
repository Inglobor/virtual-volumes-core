namespace WW.VV.Content.Perforce.ContentServer
{
    public interface IRefcountable
    {
        void AddRef();
        void ReleaseRef();
    }
}
