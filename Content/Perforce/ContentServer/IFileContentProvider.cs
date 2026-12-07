namespace WW.VV.Content.Perforce.ContentServer
{
    public interface IFileContentProvider<ContentServerRequestContextType> : IRefcountable, IDisposable where ContentServerRequestContextType: IContentServerRequestContext
    {
        bool EnsureFileHandleWithRef(ContentServerRequestContextType requestContext);
        bool EnsureContent(ContentServerRequestContextType requestContext, ulong offset, ulong length);
        ReadResult Read(ContentServerRequestContextType requestContext, byte[] buffer, ulong offset, ulong length, uint? minimalExpectedLength = null);
        ulong GetFileLength();

        /// <summary>
        /// Determines maintenance action necessity. This method should be fast as it may be called with lock held.
        /// </summary>
        MaintenanceAction CheckForMaintenance(bool terminalMaintenance);

        /// <summary>
        /// Obtains provider's usage token. This method has to be quick as it can be called in lock context.
        /// </summary>
        UsageToken GetToken();

        /// <summary>
        /// Flushes any dirty content on the provider.
        /// </summary>
        void Flush(ContentServerRequestContextType requestContext, bool terminal);
    }

    public struct UsageToken : IEquatable<UsageToken>
    {
        public UsageToken(int refs, int version)
        {
            Refs = refs;
            Opaque = version;
        }

        /// <summary>
        /// Number of references on the object.
        /// </summary>
        public int Refs { get; init; }

        /// <summary>
        /// Opaque object version identifier.
        /// </summary>
        public int Opaque { get; init; }

        public bool Equals(UsageToken other)
        {
            return Refs == other.Refs && Opaque == other.Opaque;
        }
    }

    [Flags]
    public enum MaintenanceAction
    {
        /// <summary>
        /// Maintenance not necessary.
        /// </summary>
        None = 0,

        /// <summary>
        /// Target should be flushed as part of maintenance pass.
        /// </summary>
        Flush = 1,

        /// <summary>
        /// Target should be probed for removal as part of maintenance pass.
        /// </summary>
        Remove = 2,
    }
}
