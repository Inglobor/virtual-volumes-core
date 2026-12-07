namespace WW.VV.Layers.Perforce.Workspace
{
    public class ChildNodeBase<HandleWrapperType>: IDisposable where HandleWrapperType : IDisposable
    {
        private bool disposedValue;

        private List<HandleWrapper>? m_Handles;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: Report error but don't crash
                    //Debug.Assert((m_Handles == null) || (m_Handles.Count == 0));

                    List<HandleWrapper>? handles = m_Handles;

                    m_Handles = null;

                    if (handles != null)
                    {
                        foreach (HandleWrapper handle in handles)
                        {
                            handle.Dispose();
                        }

                        handles.Clear();
                    }
                }

                disposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
