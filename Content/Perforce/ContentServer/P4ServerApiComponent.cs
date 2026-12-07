using Microsoft.Extensions.Logging;

using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Common.Components;

namespace WW.VV.Content.Perforce.ContentServer
{
    public class P4ServerApiComponent : ITickedVolumeComponent
    {
        private ServerApi m_ServerApi;
        private readonly bool m_ContentApiIsExternal;
        public ServerApi Api => m_ServerApi;

        public P4ServerApiComponent(ILogger logger):
            this(null, logger)
        {
        }

        public P4ServerApiComponent(ServerApi? externalP4ContentApi, ILogger logger)
        {
            if (externalP4ContentApi == null)
            {
                m_ServerApi = new(logger);
            }
            else
            {
                m_ContentApiIsExternal = true;
                m_ServerApi = externalP4ContentApi;
            }
        }

        public void Tick()
        {
            if (m_ContentApiIsExternal == false)
            {
                // TODO: Frequency?
                m_ServerApi.PerformMaintenance();
            }
        }

        private bool disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    if (m_ContentApiIsExternal == false)
                    {
                        m_ServerApi.Dispose();
                    }
                }

                disposedValue = true;
            }
        }
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
