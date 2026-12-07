using System.Runtime.InteropServices;

namespace WW.VV.Hosting.Server
{
    internal class PInvoke
    {
        [DllImport("WW.VV.Content.Perforce.Api.Native", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern int PreInitialize();

        public static void StaticInitialize()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                PosixPInvoke.SetLimits();
            }

            PreInitialize();
        }
    }

    internal class PosixPInvoke
    {
        public static int SetLimits()
        {
            RLimit currentLimit = new(), newLimit = new();

            if (getrlimit(RLIMIT_NOFILE, ref currentLimit) != 0)
            {
                Console.Error.WriteLine($"Failed to get rlimit: {Marshal.GetLastSystemError()}");

                return 1;
            }

            Console.WriteLine($"Current rlimit for file descriptors: {currentLimit.rlimit_cur}/{currentLimit.rlimit_max}");

            newLimit.rlimit_cur = currentLimit.rlimit_max;
            newLimit.rlimit_max = currentLimit.rlimit_max;

            if (setrlimit(RLIMIT_NOFILE, ref newLimit) != 0)
            {
                Console.Error.WriteLine($"Failed to set rlimit: {Marshal.GetLastSystemError()}");

                return 1;
            }

            Console.WriteLine($"Updated rlimit for file descriptors: {newLimit.rlimit_cur}/{newLimit.rlimit_max}");

            return 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RLimit
        {
            public ulong rlimit_cur;
            public ulong rlimit_max;
        }

        private const int RLIMIT_NOFILE = 8;

        [DllImport("libc", SetLastError = true)]
        private static extern int getrlimit(int resource, ref RLimit rlim);

        [DllImport("libc", SetLastError = true)]
        private static extern int setrlimit(int resource, ref RLimit rlim);
    }
}
