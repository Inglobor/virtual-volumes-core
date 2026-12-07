using System.Diagnostics;

using WW.VV.Content.Perforce.Common;
using WW.VV.Tests.Common;

namespace WW.VV.Content.Perforce.Api.Managed.Tests
{
    [TestClass]
    public class Stream : TestCaseBase
    {
        [TestMethod]
        public void Parse_Virtual()
        {
            Api.Managed.SingleStreamParser helper = new();

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.GetStream(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream_virtual", -1, helper._onBufferReadyInst) == PInvoke.ApiResult.Success);

            StreamDescriptor? stream = helper.GetParsedObject(Logger);

            Assert.IsNotNull(stream);
            Assert.IsTrue(stream.Type == StreamType.Virtual);
            Assert.IsNotNull(stream.ParentStreamName);
            Assert.AreEqual(stream.ParentStreamName, "//test/stream");
        }

        [TestMethod]
        public void Parse_Virtual2()
        {
            EnableLogging();

            Api.Managed.SingleStreamParser helper = new();

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.GetStream(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream_virtual2", -1, helper._onBufferReadyInst) == PInvoke.ApiResult.Success);

            StreamDescriptor? stream = helper.GetParsedObject(Logger);

            Assert.IsNotNull(stream);
            Assert.IsTrue(stream.Type == StreamType.Virtual);
            Assert.IsNotNull(stream.ParentStreamName);
            Assert.AreEqual(stream.ParentStreamName, "//test/stream_virtual");
        }

        [TestMethod]
        public void Workspace_1()
        {
            Api.Managed.SingleStreamParser helper = new();

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.CreateStreamWorkspace(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream", "vv_test_tmp4") == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.DestroyWorkspace(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "vv_test_tmp4") == PInvoke.ApiResult.Success);
        }

        [TestMethod]
        public void Sizes_1()
        {
            Api.Managed.SingleStreamParser helper = new();

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.CreateStreamWorkspace(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream", "vv_test_tmp5") == PInvoke.ApiResult.Success);

            Assert.IsTrue(Api.Managed.PInvoke.GetWorkspaceSizes(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "vv_test_tmp5", -1, DummyHandleContent, IsCancelled) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.DestroyWorkspace(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "vv_test_tmp5") == PInvoke.ApiResult.Success);
        }

        private static void DummyHandleContent(string content, uint rev, ulong size)
        {
            return;
        }

        private static int IsCancelled() => 0;
    }
}