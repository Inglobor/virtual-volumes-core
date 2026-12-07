using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Tests.Common;

namespace WW.VV.Core.Tests
{
    [TestClass()]
    public partial class CacheTests : TestCaseBase
    {
        private readonly DbgCacheBlockOwner m_DbgCacheBlockOwner = new();

        [TestMethod]
        public void Test_BlockReuse_Unused()
        {
            using Cache cache = new(Logger, 16);

            for (int index = 0; index < 128; ++index)
            {
                var block = cache.TryGetFreeBlock(null);

                Assert.IsNotNull(block);
                cache.RegisterUnusedBlock(block);
            }

            Assert.IsTrue(cache.CacheBlocksCreated <= cache.MaximumCacheSize);
            Assert.IsTrue(cache.CacheBlocksAlive <= cache.MaximumCacheSize);
        }
        [TestMethod]
        public void Test_BlockReuse_Used()
        {
            using Cache cache = new(Logger, 16);

            for (int index = 0; index < 128; ++index)
            {
                var block = cache.TryGetFreeBlock(null);

                Assert.IsNotNull(block);

                block.BindOwner(m_DbgCacheBlockOwner, BlockFlushMode.None);
                cache.RegisterUsedBlock(block);
            }

            Assert.IsTrue(cache.CacheBlocksCreated <= cache.MaximumCacheSize);
            Assert.IsTrue(cache.CacheBlocksAlive <= cache.MaximumCacheSize);
        }
    }
}