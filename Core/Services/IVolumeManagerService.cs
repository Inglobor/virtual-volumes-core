using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Common;

namespace WW.VV.Core.Services
{
    public interface IVolumeManagerService
    {
        IVolume? GetVolume(string token);
    }
}
