using Microsoft.Extensions.Logging;

using WW.VV.Tests.Common;

namespace WW.VV.Tests.Integration.Default.Support
{
    public class NtfsP4TestContextFactory : ITestContextFactory
    {
        private ILogger m_Logger;

        public NtfsP4TestContextFactory(ILogger logger)
        {
            m_Logger = logger;
        }

        public ITestContext BuildTestContext()
        {
            return new NtfsP4TestContext(m_Logger);
        }
    }

}
