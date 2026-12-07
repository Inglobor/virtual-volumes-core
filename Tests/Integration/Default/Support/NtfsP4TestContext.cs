using Microsoft.Extensions.Logging;

using System.Diagnostics;

using WW.VV.Tests.Common;
using WW.VV.Wrappers.Common;
using WW.VV.Wrappers.NTFS;

namespace WW.VV.Tests.Integration.Default.Support
{
    class NtfsP4TestContext : ITestContext
    {
        private NtfsFileSystemWrapper ConstructWrapper(ILogger logger)
        {
            // Clean the place up before creating wrapper
            {
                List<Process> processes = new();

                processes.Add(Process.Start("P4.exe", $"-p {Constants.LocalP4Server} -u {Constants.LocalP4User} -c vv-test_ue_ops clean //vv-test_ue_ops/Engine/Source/Programs/Shared/..."));

                processes.Add(Process.Start("P4.exe", $"-p {Constants.LocalP4Server} -u {Constants.LocalP4User} -c vv-test_ue_ops clean //vv-test_ue_ops/Engine/Source/Programs/UnrealBuildTool/..."));
                processes.Add(Process.Start("P4.exe", $"-p {Constants.LocalP4Server} -u {Constants.LocalP4User} -c vv-test_ue_ops clean //vv-test_ue_ops/Engine/Source/Programs/AutomationTool/..."));
                processes.Add(Process.Start("P4.exe", $"-p {Constants.LocalP4Server} -u {Constants.LocalP4User} -c vv-test_ue_ops clean //vv-test_ue_ops/Engine/Binaries/DotNET/UnrealBuildTool/... "));
                processes.Add(Process.Start("P4.exe", $"-p {Constants.LocalP4Server} -u {Constants.LocalP4User} -c vv-test_ue_ops clean //vv-test_ue_ops/Engine/Binaries/DotNET/AutomationTool/... "));

                foreach (var process in processes)
                {
                    process.WaitForExit();
                    process.Dispose();
                }
            }

            NtfsFileSystemWrapper wrapper = new NtfsFileSystemWrapper(@"c:\code\ww\ue_ops", true, false);

            return wrapper;
        }

        private readonly NtfsFileSystemWrapper m_FileSystemWrapper;

        public NtfsP4TestContext(ILogger logger)
        {
            m_FileSystemWrapper = ConstructWrapper(logger);
        }

        public IFileSystemWrapper GetFileSystem()
        {
            return m_FileSystemWrapper;
        }

        ~NtfsP4TestContext()
        {
            Dispose(disposing: false);
        }

        public void Dispose()
        {
            //if (m_AllowSerialize)
            //{
            //    m_ContentServer.Serialize();
            //}

            Dispose(disposing: true);
            GC.SuppressFinalize(true);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                m_FileSystemWrapper.Dispose();
            }
        }
    }

}
