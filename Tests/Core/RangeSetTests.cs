using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Tests.Common;

namespace WW.VV.Core.Tests
{
    [TestClass()]
    public partial class RangeSetTests : TestCaseBase
    {
        [TestMethod]
        public void Test_Insert1()
        {
            RangeSet rangeSet = new RangeSet();

            rangeSet.Insert(new Range(0, 4096));

            Assert.IsTrue(rangeSet.Contains(new Range(0, 4096)));
            Assert.IsTrue(rangeSet.Contains(new Range(0, 1024)));
            Assert.IsFalse(rangeSet.Contains(new Range(1024, 4096)));
            Assert.IsFalse(rangeSet.Contains(new Range(6144, 4096)));
            Assert.IsTrue(rangeSet.GetEndOffset() == 4096);
        }
        [TestMethod]
        public void Test_Intersect1()
        {
            RangeSet rangeSet = new RangeSet();

            rangeSet.Insert(new Range(4096, 4096));

            Assert.IsTrue(rangeSet.Intersects(new Range(4096, 4096)));
            Assert.IsTrue(rangeSet.Intersects(new Range(0, 4097)));
            Assert.IsTrue(rangeSet.Intersects(new Range(6144, 4097)));
            Assert.IsFalse(rangeSet.Intersects(new Range(0, 4096)));
            Assert.IsFalse(rangeSet.Intersects(new Range(0, 1024)));
            Assert.IsFalse(rangeSet.Intersects(new Range(8192, 1024)));
            Assert.IsFalse(rangeSet.Intersects(new Range(16384, 1024)));
        }
        [TestMethod]
        public void Test_Intersect2()
        {
            RangeSet rangeSet = new RangeSet();

            Assert.IsFalse(rangeSet.Intersects(new Range(0, 4096)));
            Assert.IsFalse(rangeSet.Intersects(new Range(0, 1024)));
            Assert.IsFalse(rangeSet.Intersects(new Range(8192, 1024)));
            Assert.IsFalse(rangeSet.Intersects(new Range(16384, 1024)));
        }
    }
}