using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Adapters.TFS
{
    /// <summary>
    /// IO-specific Volume routines.
    /// </summary>
    partial class Volume
    {
        internal bool HandleCreateRequest(ObjectPathEntry path, FSOCreationDisposition creationDisposition, FSOAccess accessMode, FSOShareMode shareMode, FSOAttributes flagsAndAttributes, out NTStatus status, out FSOOpenResult createResult, out HandleWrapperBase handle)
        {
            return m_Root.HandleCreateRequest(path, creationDisposition, accessMode, shareMode, flagsAndAttributes, out status, out createResult, out handle);
        }
    }
}
