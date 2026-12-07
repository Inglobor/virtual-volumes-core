using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;

namespace WW.VV.Content.Perforce.ContentServer
{
    /// <summary>
    /// Represents semi-static/read-only source of specific P4 information.
    /// </summary>
    /// <remarks>
    /// Implementation is not expected to cover all possible information types, and the implementation is expected to respond with _bool_ indicating query match & a result when relevant.
    /// 
    /// TDB whether there should be some flag set to indicate data type support or just "yield false on response".
    /// </remarks>
    public interface IContentSource: IDisposable
    {
        /// <summary>
        /// Full server + port address of the server the content source represents. This includes potential protocol and other relevant parts (e.g. `ssl:myperforce:1666`.
        /// </summary>
        string ServerAndPort { get; }

        ContentSourceCapabilities Capabilities { get; }
    }

    public interface IStructuralContentSource: IContentSource
    {
        /// <summary>
        /// Root path of the information contained within the source, if defined. Any query made against the source is expected to be made with paths relative to the root.
        /// </summary>
        string? Root { get; }

        bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, List<IP4FileSystemObjectInfo> objects);
    }
    public interface IFileInfoContentSource: IContentSource
    {
        /// <summary>
        /// Gets file node by path. TODO semantics.
        /// </summary>       
        bool GetNode(ITmpCsRequestContext context, string depotPath, uint changelist, ILogger logger, [NotNullWhen(true)] out IP4FileInfo? node);
    }
    public interface IFileContentSource : IContentSource
    {
        /// <summary>
        /// Gets file content at given extent.
        /// </summary>
        /// <param name="context">Operation context.</param>
        /// <param name="depotPath">Depot path of the file</param>
        /// <param name="fileRevision">Revision of the file.</param>
        /// <param name="buffer">Buffer to read into (TODO use wrapper).</param>
        /// <param name="offset">Offset to read from.</param>
        /// <param name="length">Maximum number of bytes to read.</param>
        /// <param name="bytesRead">Actual number of bytes read.</param>
        /// <param name="minimalExpectedLength">??? TODO</param>
        /// <returns>True iff read succeeded.</returns>
        bool GetFileContent(ITmpCsRequestContext context, string depotPath, uint fileRevision, ContentKey? contentKey, byte[] buffer, ulong offset, uint length, out uint bytesRead, uint minimalExpectedLength, ulong fileSizeEstimate);
    }
}
