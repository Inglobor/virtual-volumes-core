using System.Runtime.InteropServices;
using System.Text;

namespace WW.VV.Core.APIs
{
    public interface IIoRequestContext: IDisposable
    {
        ICanonicElementCache CanonicObjectNameCache { get; }
        StringBuilder StringBuilder { get; }

        byte[] ScratchSpace { get; }
        GCHandle PinnedScratchSpace { get; }

        bool OverrideWriteAccessCheck { get; set; }

        void Reset();
    }
}