using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Reflection.Metadata;
using System.Text;

using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Tests.Common;

namespace WW.VV.Content.Perforce.Api.Managed.Tests
{
    [TestClass]
    public class Workspace : TestCaseBase
    {
        [TestMethod]
        public void Parse_LocalSample()
        {
            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);

            GenericStdOutHelper genericStdOutHelper = new GenericStdOutHelper();

            Assert.IsTrue(Api.Managed.PInvoke.PrintWorkspace(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "vv-test_localhost_eu-ops", "-F %Root%", true, genericStdOutHelper._onBufferReadyInst) == PInvoke.ApiResult.Success);
            Assert.IsTrue(genericStdOutHelper.m_Props.ContainsKey("Root"));

            string localPath = genericStdOutHelper.m_Props["Root"];

            Api.Managed.WorkspaceFileRecordHandler helper = new(CancellationToken.None);

            Assert.IsTrue(Api.Managed.PInvoke.GetWorkspaceContent(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, Constants.LocalP4TestStreamWorkspace, null, Api.Managed.WorkspaceFileRecordHandler.Fields, helper._onBufferReadyInst, helper.IsCancelledCallback) == PInvoke.ApiResult.Success);

            Assert.IsTrue(helper.GetContent(out DepotDirectoryNode? xnode));

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }

        [TestMethod]
        public void Remote_Sizes_Tree()
        {
            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);

            Api.Managed.DepotFileSizeRecordHandler helper = new(CancellationToken.None);

            Assert.IsTrue(Api.Managed.PInvoke.GetWorkspaceSizes(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "vv-test_localhost_TEST", -1, helper._onRecordReadyInst, helper.IsCancelledCallback) == PInvoke.ApiResult.Success);

            Assert.IsTrue(helper.GetContent(out DirNodeEntry2? xnode));

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }

        [TestMethod]
        public void Sync_LocalSample()
        {
            string p4Server = Constants.LocalP4Server;
            string p4User = Constants.LocalP4User;
            string p4Workspace = Constants.LocalP4TestWorkspace;
            uint revision = 10;

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle, new PInvoke.HandleTraceCallback((message, severity) => LogMessage(message))) == PInvoke.ApiResult.Success);

            GenericStdOutHelper genericStdOutHelper = new GenericStdOutHelper();

            Assert.IsTrue(Api.Managed.PInvoke.SyncWorkspaceOnServer(handle, p4Server, p4User, null, null, p4Workspace, revision, genericStdOutHelper._onBufferReadyInst) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.SyncWorkspaceOnServer(handle, p4Server, p4User, null, null, p4Workspace, revision, genericStdOutHelper._onBufferReadyInst) == PInvoke.ApiResult.Success);

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }

        private static void LogMessage(string message)
        {
            Logger?.LogInformation(message);
        }
    }
}