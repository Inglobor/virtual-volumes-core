using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Common
{
    public static class FileTimeExtensions
    {
        public static System.Runtime.InteropServices.ComTypes.FILETIME ToInteropFileTime(this DateTime value)
        {
            System.Runtime.InteropServices.ComTypes.FILETIME ft = new();
            long ftValue = value.ToFileTime();

            ft.dwHighDateTime = (int)(ftValue >> 32);
            ft.dwLowDateTime = (int)(ftValue & 0xffffffff);

            return ft;
        }
        public static ulong ToUlongFileTime(this System.Runtime.InteropServices.ComTypes.FILETIME value)
        {
            return (((uint) value.dwLowDateTime) | (((ulong) value.dwHighDateTime) << 32));
        }

        public static DateTime ToDateTime(this System.Runtime.InteropServices.ComTypes.FILETIME time)
        {
            ulong fileTime = time.ToUlongFileTime();

            return DateTime.FromFileTimeUtc((long) fileTime);
        }
    }
}
