using WW.VV.Content.Perforce.Api.Managed;

namespace WW.VV.Content.Perforce.ContentServer.Standard.Streaming
{
    interface IFileStreamingClient
    {
        DepotObjectHandle TypedHandle { get; }

        void NotifyIoComplete(ulong totalBytesWritten, bool ioResult);
        void NotifyWrittenOffset(ulong notifyWriteOffset);
        void HandleExtentWrite(StreamingRequestExtent value, byte[] bytes, int bytesWritten);

        bool PerformIo(IWriteCallback writeCallback, ulong? offset, ulong? length);

        bool Verbose { get; }
    }


    //interface IFileStreamingClient
    //{

    //    void NotifyIoComplete(ulong totalBytesWritten, bool ioResult);
    //    void NotifyWrittenOffset(ulong notifyWriteOffset);
    //    void HandleExtentWrite(StreamingRequestExtent value, byte[] bytes, int bytesWritten);
    //}
}
