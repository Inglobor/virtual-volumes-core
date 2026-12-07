using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Tests.Integration.Default
{
    [TestClass]
    public class LargeWrite : TestCaseBase
    {
        [TestCase(Label = "Writes large file into the workspace")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void WriteLargeFile(IFileSystemWrapper fileSystem)
        {
            // Create the file
            byte[] buffer = new byte[1024 * 1024];

            for (int index = 0; index < buffer.Length; ++index)
            {
                buffer[index] = (byte) index;
            }

            var accessor = fileSystem.CreateFile("/a", DesiredAccess.GenericWrite, DesiredShare.Any, CreationDisposition.CreateNew, CreationOptions.Normal, out ErrorCode errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            //const int fileBlocks = 2047;  // This is "for later stages", as of now 2 GB takes close to 10 minutes on VV.
            const int fileBlocks = 40;
            //const int fileBlocks = 20;

            for (int blockOffset = 0; blockOffset < fileBlocks; ++blockOffset)
            {
                bool writeResult = accessor.Write(buffer, (uint) buffer.Length, out uint bytesWritten, out errorCode);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(errorCode == ErrorCode.Success);
                Assert.IsTrue(bytesWritten == buffer.Length);
            }

            accessor.Dispose();
        }
        [TestCase(Label = "Writes large file into the workspace")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void WriteVeryLargeFile(IFileSystemWrapper fileSystem)
        {
            // Create the file
            byte[] buffer = new byte[1024 * 1024];

            for (int index = 0; index < buffer.Length; ++index)
            {
                buffer[index] = (byte) index;
            }

            var accessor = fileSystem.CreateFile("/a", DesiredAccess.GenericWrite, DesiredShare.Any, CreationDisposition.CreateNew, CreationOptions.Normal, out ErrorCode errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            const int fileBlocks = 1024;  // ~11 secs..

            for (int blockOffset = 0; blockOffset < fileBlocks; ++blockOffset)
            {
                bool writeResult = accessor.Write(buffer, (uint) buffer.Length, out uint bytesWritten, out errorCode);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(errorCode == ErrorCode.Success);
                Assert.IsTrue(bytesWritten == buffer.Length);
            }

            // Soak..
            // Thread.Sleep(TimeSpan.FromMinutes(10));

            accessor.Dispose();
        }
    }
}