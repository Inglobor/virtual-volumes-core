using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Tests.Common;

namespace WW.VV.Content.Perforce.Api.Managed.Tests
{
    public partial class Node : TestCaseBase
    {
        [TestMethod]
        public void ServerApi_Local()
        {
            using ServerApi api = new();

            bool result = api.GetDepotNodeContent(Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/test_content_1/", 11, 0, false, out int actual, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs);

            Assert.IsTrue(result);
            Assert.AreEqual(actual, 11);
            Assert.IsTrue(files != null && files.Count == 1);
            Assert.IsTrue(files[0].DepotPath == "//test/test_content_1/c");
            Assert.IsTrue(dirs != null && dirs.Count == 1);
            Assert.IsTrue(dirs[0].Name == "gg");
        }
        [TestMethod]
        public void ServerApi_NoRevisions()
        {
            using ServerApi api = new();

            bool result = api.GetDepotNodeContent(Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/test_content_2/", 11, 0, false, out int actual, out List<NamedFileNodeEntry>? files, out List<DirNodeEntry>? dirs);

            Assert.AreEqual(actual, -1, "Repository should not contain any changelists at given path at this revision.");

            Assert.IsTrue(result);
            Assert.IsTrue(files != null && files.Count == 0);
            Assert.IsTrue(dirs != null && dirs.Count == 0);
        }

        [TestMethod]
        public void ServerApi_Tree_InnerDir()
        {
            using ServerApi api = new();

            bool result = api.GetTreeContent(Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/test_content_1/", 37, out IDepotDirectoryNode4? node, CancellationToken.None);

            Assert.IsTrue(result);
            Assert.IsNotNull(node);

            var dir = node as IDepotDirectoryNode4;

            Assert.IsNotNull(dir);
        }

        [TestMethod]
        public void ServerApi_Tree_LeafDir()
        {
            using ServerApi api = new();

            bool result = api.GetTreeContent(Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream/a/b", 10, out IDepotDirectoryNode4? node, CancellationToken.None);

            Assert.IsTrue(result);
            Assert.IsNotNull(node);

            var dir = node as IDepotDirectoryNode4;

            Assert.IsNotNull(dir);
        }

        [TestMethod]
        public void ServerApi_Tree_VirtualStream()
        {
            using ServerApi api = new();

            bool result = api.GetStreamContent(Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/stream_virtual", 10, out IDepotDirectoryNode4? node, CancellationToken.None);

            Assert.IsTrue(result);
            Assert.IsNotNull(node);

            var dir = node as IDepotDirectoryNode4;

            Assert.IsNotNull(dir);
            Assert.IsTrue(dir.Children.Any(c => c.NameString?.Equals("a") == true));
        }

        [TestMethod]
        public void ServerApi_Sizes()
        {
            using ServerApi api = new();

            bool result = api.GetStreamSizes(Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/test_content_1", 11, out IDepotDirectoryNode4? node, CancellationToken.None);

            Assert.IsTrue(result);
            Assert.IsNotNull(node);
        }
    }
}