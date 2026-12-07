namespace WW.VV.Core
{
    public interface ILayerLoadContext
    {
        bool HasName { get; }

        void AddBaseContent(string folderPath);
        //void ResolveManifest(string manifestRootPath);
        void BindName(string name);
        void ResolveToLayer();
    }
}