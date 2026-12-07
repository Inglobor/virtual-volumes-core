using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Core.APIs;

namespace WW.VV.Core.Helpers
{
    public static class ApiHelpers
    {
        public static bool IsWriteAccess(VoAccessFlags accessFlags, VoAccessorOptions options = VoAccessorOptions.Standard)
        {
            return ((accessFlags & VoAccessFlags.AnyContentWrite) != 0);
        }
    }
}
