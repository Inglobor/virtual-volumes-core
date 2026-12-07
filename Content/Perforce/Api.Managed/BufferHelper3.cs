using System.Runtime.InteropServices;

namespace WW.VV.Content.Perforce.Api.Managed
{
    public class BufferHelper3
    {
        internal readonly PInvoke.HandleContentCallback2 _onBufferReadyInst;
        public readonly IntPtr _onBufferReadyFnPtr;

        private IWriteCallback m_WriteCallback;
        private bool m_ExpandLfToCrLf;

        private ulong m_ActualWriteLength = 0;
        private ulong m_Dbg_SuccessFullWriteLength = 0;

        public BufferHelper3(IWriteCallback writeCallback, bool expandLfToCrLf, ulong? expectedWriteLength)
        {
            _onBufferReadyInst = new PInvoke.HandleContentCallback2(OnBufferReady);
            _onBufferReadyFnPtr = Marshal.GetFunctionPointerForDelegate(_onBufferReadyInst);

            m_WriteCallback = writeCallback;
            m_ExpandLfToCrLf = expandLfToCrLf;
        }

        void OnBufferReady(IntPtr buffer, int length, int isTextual, int writeFromBeginning)
        {
            if (isTextual == 0)
            {
                m_ExpandLfToCrLf = false;
            }

            m_WriteCallback.ProcessData(buffer, length, m_ExpandLfToCrLf, writeFromBeginning != 0);
        }
    }
}

