using WW.VV.Content.Perforce.ContentServer.Standard;

namespace WW.VV.Content.Perforce.ContentServer.Tests
{
    [TestClass]
    public class Fragments
    {
        [TestMethod]
        public void GetOffsets()
        {
            Assert.IsTrue(FragmentOffsetHelper.GetStreamingBlockExtent(true, 0) == (0, ulong.MaxValue));
            Assert.IsTrue(FragmentOffsetHelper.GetStreamingBlockExtent(false, 31457280) == (31457280, 1024 * 1024));
            Assert.IsTrue(FragmentOffsetHelper.GetStreamingBlockExtent(false, 35651584) == (33554432, 16 * 1024 * 1024));
            Assert.IsTrue(FragmentOffsetHelper.GetStreamingBlockExtent(false, 42991616) == (33554432, 16 * 1024 * 1024));
            Assert.IsTrue(FragmentOffsetHelper.GetStreamingBlockExtent(false, 53477376) == (50331648, 16 * 1024 * 1024));
        }
    }
}