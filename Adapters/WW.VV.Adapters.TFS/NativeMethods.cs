using System.Runtime.InteropServices;

namespace WW.VV.Adapters.TFS
{
    static class NativeMethods
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool GetVolumeInformation(string path, System.Text.StringBuilder nameBuffer, int nameBufferLength, out uint serialNumber, out uint maxComponentLength, out uint featureFlags, System.Text.StringBuilder fsNameBuffer, int fsNameBufferLength);

    }

}