using System.Diagnostics;
using System.Reflection.Metadata;
using System.Text;

using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Tests.Common;

namespace WW.VV.Content.Perforce.Api.Managed.Tests
{
    [TestClass]
    public class Shelve : TestCaseBase
    {
        [TestMethod]
        public void Parse_LocalSample()
        {
            Api.Managed.ShelveParser helper = new();

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.GetShelve(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, 15, helper._onBufferReadyInst) == PInvoke.ApiResult.Success);

            ShelveDescriptor? shelve = helper.GetParsedObject(Logger);

            Assert.IsNotNull(shelve);
            Assert.IsTrue(shelve.Files.Count == 2);
            Assert.IsTrue(shelve.Files[0].DepotPath == "//test/stream/a/b/f");
            Assert.IsTrue(shelve.Files[1].DepotPath == "//test/stream/a/d");
            Assert.IsTrue(shelve.Files[0].Change == ChangeType.Add);
            Assert.IsTrue(shelve.Files[1].Change == ChangeType.Update);
            Assert.IsTrue(shelve.Files[0].FileRevision == 1);
            Assert.IsTrue(shelve.Files[1].FileRevision == 1);
            Assert.IsTrue(shelve.Files[0].TypeFlags == ContentServer.FileTypeFlags.Text);
            Assert.IsTrue(shelve.Files[1].TypeFlags == ContentServer.FileTypeFlags.Text);

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }

        [TestMethod]
        public void PrintShelvedFile()
        {
            using MemoryStream stream = new();
            
            Api.Managed.BufferHelper helper = new(stream);

            Assert.IsTrue(Api.Managed.PInvoke.Initialize(out IntPtr handle) == PInvoke.ApiResult.Success);
            Assert.IsTrue(Api.Managed.PInvoke.PrintFileByRevision(handle, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream/a/b/f", 15, true,  helper._onBufferReadyInst, true, 0, 0, PrintLineEndingFormat.Windows, false) == PInvoke.ApiResult.Success);

            string testData = "Lorem ipsum";
            byte[] rawData = Encoding.Default.GetBytes(testData);

            Assert.IsTrue(TestCaseBase.ByteArrayCompare(stream.ToArray(), rawData));

            Assert.IsTrue(Api.Managed.PInvoke.Finalize(handle) == PInvoke.ApiResult.Success);
        }

        [TestMethod]
        public void ServerApi_Tree()
        {
            using ServerApi api = new();

            bool result = api.GetShelveContent(Constants.LocalP4Server, Constants.LocalP4User, null, null, 15, "//", out IDirNodeEntry3? node);

            Assert.IsTrue(result);
            Assert.IsNotNull(node);

            Assert.IsTrue(node.Children.ContainsKey("test"));

            IDirNodeEntry3? node_Depot = (node.Children["test"] as IDirNodeEntry3);

            Assert.IsNotNull(node_Depot);
            Assert.IsFalse(string.IsNullOrWhiteSpace(node_Depot.Name));
            Assert.IsTrue(node_Depot.Children.ContainsKey("stream"));

            IDirNodeEntry3? node_Stream = node_Depot.Children["stream"] as IDirNodeEntry3;

            Assert.IsNotNull(node_Stream);
            Assert.IsTrue(node_Stream.Children.ContainsKey("a"));

            IDirNodeEntry3? node_A = node_Stream.Children["a"] as IDirNodeEntry3;

            Assert.IsNotNull(node_A);
            Assert.IsFalse(string.IsNullOrWhiteSpace(node_A.Name));
            Assert.IsTrue(node_A.Children.ContainsKey("d"));

            IFileNodeEntry3? node_D = node_A.Children["d"] as IFileNodeEntry3;

            Assert.IsNotNull(node_D);
            Assert.IsFalse(string.IsNullOrWhiteSpace(node_D.Name));
            Assert.IsTrue(node_D.FileRevision == 1);
            Assert.IsTrue(node_D.Changelist == 15);
            Assert.IsTrue(node_D.FileChangeTime != 0);
            Assert.IsTrue(node_D.ChangelistTime != 0);
            Assert.IsTrue(node_D.TypeFlags == FileTypeFlags.Text);
            Assert.IsTrue(node_D.FileSize != 0);
        }
    }
}