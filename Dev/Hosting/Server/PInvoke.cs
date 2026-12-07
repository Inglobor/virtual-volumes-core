using System.Runtime.InteropServices;

namespace WW.VV.Dev.Hosting.Server
{
    internal class PInvoke
    {
        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern int PreInitialize();
    }
}
