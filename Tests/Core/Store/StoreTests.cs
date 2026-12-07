using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Tests.Common;
using WW.VV.Core.APIs;

namespace WW.VV.Core.Tests.Store
{
    [TestClass()]
    public partial class StoreTests : TestCaseBase
    {
        private string? m_RootPath;

        private void Init()
        {
            m_RootPath = $"{Path.GetTempPath()}VV_Tests{Path.DirectorySeparatorChar}Store{GetTestSpecificPath()}{Path.DirectorySeparatorChar}";

            if (Directory.Exists(m_RootPath))
            {
                Directory.Delete(m_RootPath, true);
            }

            Directory.CreateDirectory(m_RootPath);
        }

        [TestMethod]
        public void Test_ContentAccess_Present()
        {
            Init();

            var store = Stores.Factory.GetStore(m_RootPath);
            using IoRequestContext ioRequestContext = IoRequestContext.DbgCreate();

            byte[] payload = CreatePayload(12345);
            ulong objectID = 17, offset = 12 * 16384;

            var storeObject = store.GetStorageObject(ioRequestContext, objectID);
            bool writeResult = storeObject.Write(payload, offset, (uint) payload.Length, out SystemErrorCode errorCode, Logger);

            Assert.IsTrue(writeResult);
            Assert.IsTrue(errorCode == SystemErrorCode.Success);

            byte[] buffer = new byte[payload.Length];
            bool readResult = storeObject.Read(buffer, offset, (uint) payload.Length, out uint bytesRead, out errorCode, Logger);

            Assert.IsTrue(readResult);
            Assert.IsTrue(errorCode == SystemErrorCode.Success);
            Assert.IsTrue(bytesRead == (uint) payload.Length);
            Assert.IsTrue(ByteArrayCompare(payload, buffer));
        }
        [TestMethod]
        public void Test_ContentAccess_Absent()
        {
            Init();

            using IoRequestContext ioRequestContext = IoRequestContext.DbgCreate();

            var store = Stores.Factory.GetStore(m_RootPath);

            byte[] payload = CreatePayload(12345);
            ulong objectID = 17, offset = 12 * 16384;

            var storeObject = store.GetStorageObject(ioRequestContext, objectID);
            bool writeResult = storeObject.Write(payload, offset, (uint) payload.Length, out SystemErrorCode errorCode, Logger);

            Assert.IsTrue(writeResult);
            Assert.IsTrue(errorCode == SystemErrorCode.Success);

            byte[] buffer = new byte[payload.Length];
            var storeObject2 = store.GetStorageObject(ioRequestContext, objectID + 1);
            bool readResult = storeObject2.Read(buffer, offset, (uint)payload.Length, out uint bytesRead, out errorCode, Logger);

            Assert.IsTrue((readResult == false) || (Environment.OSVersion.Platform == PlatformID.Unix));
            Assert.IsTrue(bytesRead == 0);
            // Assert.IsTrue(errorCode == SystemErrorCode.Success);
        }
    }
}