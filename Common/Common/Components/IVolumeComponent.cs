using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Common.Components
{
    public interface IVolumeComponent: IDisposable
    {
    }

    /// <summary>
    /// Represents volume component which it ticked periodically (once every several seconds or less frequently) from maintenance thread/task.
    /// </summary>
    public interface ITickedVolumeComponent : IVolumeComponent
    {
        void Tick();
    }
}
