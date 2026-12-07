using Microsoft.Extensions.Logging;

using System.Diagnostics;

using WW.VV.Core;

namespace WW.VV.Adapters.TFS
{
    // Note: This is Windows-only, obviously!
    // TODO: Add some sort of "this really is for Windows, this file is Windows-only etc."

    /// <summary>
    /// Implements TFS interface through VV volume.
    /// </summary>
    partial class FileSystem
    {
        private int Read_Impl(IoRequestContext ioRequestContext, IVolumeObjectAccessor accessor, object fileDesc, IntPtr Buffer, ulong Offset, uint Length, out uint BytesTransferred)
        {
            BufferAdapter buffer = new(Buffer);
            SystemErrorCode result = accessor.Read(Offset, ref buffer, Length, out BytesTransferred, context: ioRequestContext);

            if (m_Volume.Logger.IsEnabled(LogLevel.Trace))
            {
                m_Volume.Logger.LogTrace("TFS file system: read complete, {target}: {offset}+{length}: {result}", accessor.Name, Offset, Length, result);
            }

            return SystemErrorCodeToNTStatus(result);
        }

        private int Write_Impl(IoRequestContext ioRequestContext, IVolumeObjectAccessor accessor, object FileDesc, IntPtr Buffer, ulong Offset, uint Length, bool WriteToEndOfFile, bool ConstrainedIo, out uint BytesTransferred, out Fsp.Interop.FileInfo FileInfo)
        {
            BytesTransferred = 0;
            FileInfo = new();

            ioRequestContext.OverrideWriteAccessCheck = true;

            BufferAdapter buffer = new(Buffer);
            SystemErrorCode result = accessor.Write(WriteToEndOfFile, ConstrainedIo, Offset, ref buffer, Length, out BytesTransferred, context: ioRequestContext);

            var infoResult = GetPostOpFileInfo(ioRequestContext, ref FileInfo, accessor);

            System.Diagnostics.Debug.Assert(infoResult == SystemErrorCode.Success);

            return SystemErrorCodeToNTStatus(result);
        }
    }
}