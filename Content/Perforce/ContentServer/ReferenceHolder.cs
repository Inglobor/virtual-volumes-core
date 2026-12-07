using WW.VV.Content.Perforce.ContentServer.Standard;

namespace WW.VV.Content.Perforce.ContentServer
{
    public class ReferenceHolder<ContentType> : IDisposable where ContentType : IRefcountable
    {
        public ContentType? Content { get; private set; }

        public ReferenceHolder(ContentType content)
        {
            Bind(content);
        }
        private ReferenceHolder()
        {
        }

        public void Dispose()
        {
            Unbind();
        }

        internal static ReferenceHolder<ContentType> CreateForCache()
        {
            return new();
        }

        internal void Bind(ContentType content)
        {
            Content = content;
            content.AddRef();
        }
        internal void Unbind()
        {
            Content?.ReleaseRef();
            Content = default;
        }

        internal void OnReleaseToCache()
        {
            Unbind();
        }
    }
}
