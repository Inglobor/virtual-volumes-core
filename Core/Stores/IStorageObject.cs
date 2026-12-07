using Microsoft.Extensions.Logging;

using WW.VV.Core.APIs;

namespace WW.VV.Core.Stores;

public interface IStorageObject : IDisposable
{
    bool Read(Span<byte> buffer, ulong readOffset, uint readLength, out uint bytesRead, out SystemErrorCode errorCode, ILogger logger);
    bool Write(Span<byte> buffer, ulong writeOffset, uint writeLength, out SystemErrorCode errorCode, ILogger logger);

    ulong ID { get; }

    void ReserveLength(ulong maxOffset);

    // TODO: Additional maintenance operations?
    // Delete();
    // Trim();
    // Flush(); / Dispose?
}
