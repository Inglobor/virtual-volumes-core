namespace WW.VV.Core.APIs
{
    
    public interface IExtendedAttributeAccessor
    {
        SystemErrorCode GetLength(IIoRequestContext ioRequestContext, out ulong length);
        SystemErrorCode Read(IIoRequestContext ioRequestContext, IntPtr buffer, ulong bufferLength, out ulong bytesRead);
        SystemErrorCode Write(IIoRequestContext ioRequestContext, IntPtr buffer, ulong bufferLength);
        SystemErrorCode Delete(IIoRequestContext ioRequestContext);
        void Release();
    }

    public interface IExtendedAttributeAccessorMaterializer
    {
        /// <summary>
        /// Actual accessor materialized following the wait.
        /// TODO: Remove this in favor of `Wait` result semantics.
        /// </summary>
        IExtendedAttributeAccessor? Accessor { get; }

        /// <summary>
        /// If set, the accessor granted also created a brand new EA.
        /// </summary>
        bool CreatedNew { get; }

        void Destroy(IIoRequestContext context);

        /// <summary>
        /// Blocks until the accessor is available, or until materialization failure.
        /// </summary>
        /// <returns>True iff materialization succeeded.</returns>
        bool Wait();
    }

    // public struct
}