namespace WW.VV.Core.Stores;

/// <summary>
/// Represents store capable of persisting blocks of content, keyed by content ID and block offset.
/// </summary>
/// <remarks>
/// Block offsets are expected to be aligned but write lengths may vary.
/// 
/// IO operations here should "know" extents rather than "read everything and tell me how many bytes is it".
/// </remarks>
public interface ILocalStore: IDisposable
{
    // TODO: Enrich signatures in terms of error reporting?

    /// <summary>
    /// Reads given content from the store.
    /// </summary>
    /// <param name="objectID">ID of the object to obtain content for.</param>
    /// <param name="buffer">Buffer to store content to.</param>
    /// <param name="contentOffset">Offset within object-specific content this operation accesses.</param>
    /// <param name="requestedReadLength">Length of the content this operation requests. TODO isn't Span enough?</param>
    /// <param name="bytesRead">Actual length of the content obtained from store.</param>
    /// <returns>True if operation succeeded.</returns>
    //bool Read(ulong objectID, Span<byte> buffer, ulong contentOffset, ulong requestedReadLength, out uint bytesRead);

    /// <summary>
    /// Writes given content to the store.
    /// </summary>
    /// <param name="objectID">ID of the object this content pertains to.</param>
    /// <param name="payload">Payoad to write.</param>
    /// <param name="contentOffset">Offset within object-specific content this write represents.</param>
    /// <param name="regionLength">Length of the object-specific content this write represents (possibly beyond payload length).</param>
    /// <returns>True if operation succeeded.</returns>
    //bool Write(ulong objectID, Span<byte> payload, ulong contentOffset, ulong regionLength);

    IStorageObject GetStorageObject(IoRequestContext context, ulong contentID);
    string GetStorageFragmentPath(UInt128 contentID);
    bool DestroyStorageObject(IoRequestContext context, ulong contentID);
    FragmentMoveResult MoveFragmentByHandle(IoRequestContext context, Microsoft.Win32.SafeHandles.SafeFileHandle handle, UInt128 contentID, string originPath);

    /// <summary>
    /// Checks whether the store can accept more content.
    /// </summary>
    bool HasCapacityAvailable(IoRequestContext context);

    /// <summary>
    /// Gets the amount of disk space available in the storage.
    /// </summary>
    bool GetFreeDiskSpace(out ulong freeSpaceInBytes);

    /// <summary>
    /// Dummy maintenance method until some ticker can be injected.
    /// </summary>
    void DoMaintenance();
}
