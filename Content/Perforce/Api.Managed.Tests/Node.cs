using WW.VV.Content.Perforce.Common;
using WW.VV.Tests.Common;

namespace WW.VV.Content.Perforce.Api.Managed.Tests
{
    [TestClass]
    public partial class Node : TestCaseBase
    {
        [TestMethod]
        public void Node_Local()
        {
            Api.Managed.StdOutHelper helper = new();
            Api.Managed.AnyStdOutHelper helper2 = new();

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.GetNodeContent(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/test_content_1/", Api.Managed.AnyStdOutHelper.FieldsWithDir, 11, 0, out int actual, helper._onBufferReadyInst, helper2._onBufferReadyInst) == PInvoke.ApiResult.Success);

            Assert.AreEqual(actual, 11);

            bool result = helper2.GetContent(out List<NamedFileNodeEntry> files, out List<DirNodeEntry> dirs);

            Assert.IsTrue(result);
            Assert.IsTrue(files.Count == 1);
            Assert.IsTrue(files[0].DepotPath == "//test/test_content_1/c");
            Assert.IsTrue(dirs.Count == 1);
            Assert.IsTrue(dirs[0].Name == "gg");

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }
        [TestMethod]
        public void Node_NoRevisions()
        {
            Api.Managed.StdOutHelper helper = new();
            Api.Managed.AnyStdOutHelper helper2 = new();

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.GetNodeContent(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/test_content_1/", Api.Managed.AnyStdOutHelper.Fields, 5, 0, out int actual, helper._onBufferReadyInst, helper2._onBufferReadyInst) == PInvoke.ApiResult.Success);

            Assert.AreEqual(actual, -1, "Repository should not contain any changelists at given path at this revision.");

            bool result = helper2.GetContent(out List<NamedFileNodeEntry> files, out List<DirNodeEntry> dirs);

            Assert.IsTrue(result);
            Assert.IsTrue(files.Count == 0);
            Assert.IsTrue(dirs.Count == 0);

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }
    }
}