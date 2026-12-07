namespace WW.VV.Adapters.TFS.Native
{
#warning TODO: All imported from 'C:\code\R-main\Tech\Windows\System\Test\Client\Common\Core\Kernel\Native\NativeMethods.cs'. It won't work as-is due to PInvoke adjustments etc.

    public struct InteropContext
    {
        /// <summary>
        /// ID of IO context backing the request. The id is 0 to 'IO context count' - 1, where the 'IO context count'
        /// is configured for the volume.
        /// </summary>
        public uint IOContextID { get; set; }

        /// <summary>
        /// Key assigned to the accessor.
        /// </summary>
        /// <remarks>
        /// Key is opaque to the kernel level. Local semantics is as follows: key comprises of two 32-bit values, 
        /// the high one is actual accessor context ID (which is reusable) whereas the low one is reuse counter
        /// for given accessor. This allows non-contention access to linear lookup while protecting against stale
        /// requests.
        /// </remarks>
        public ulong AccessorKey { get; set; }
    }

}
