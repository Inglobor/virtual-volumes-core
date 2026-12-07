using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Tests.Integration.Default
{
    [TestClass]
    public class LargeRead : TestCaseBase
    {
        public class Setup: TestCustomizationBase
        {
            public bool RestartAfterSetup { get; init; }

            public Setup()
            {
            }
            public Setup(bool restartAfterSetup = false)
            {
                RestartAfterSetup = restartAfterSetup;
            }
            public string TestFilePath { get; init; } = "/a";

            public override void OnSetup(IFileSystemWrapper fileSystem)
            {
                base.OnSetup(fileSystem);

                // Create the file
                byte[] buffer = new byte[1024 * 1024];

                for (int index = 0; index < buffer.Length; ++index)
                {
                    buffer[index] = (byte)index;
                }

                var accessor = fileSystem.CreateFile(TestFilePath, DesiredAccess.GenericWrite, DesiredShare.Any, CreationDisposition.CreateNew, CreationOptions.Normal, out ErrorCode errorCode);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(errorCode == ErrorCode.Success);

                //const int fileBlocks = 2047 * 5;  // This is "for later stages", as of now 2 GB takes close to 10 minutes on VV.
                const int fileBlocks = 1024;
                //const int fileBlocks = 250;
                //const int fileBlocks = 40;
                //const int fileBlocks = 20;

                for (int blockOffset = 0; blockOffset < fileBlocks; ++blockOffset)
                {
                    bool writeResult = accessor.Write(buffer, (uint)buffer.Length, out uint bytesWritten, out errorCode);

                    Assert.IsTrue(writeResult);
                    Assert.IsTrue(errorCode == ErrorCode.Success);
                    Assert.IsTrue(bytesWritten == buffer.Length);
                }

                accessor.Dispose();

                if (RestartAfterSetup)
                {
                    fileSystem.Restart();
                }
            }
        }

        [TestCase(Label = "Reads large file from the workspace")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        [SetupCustomizationAttribute(typeof(Setup))]
        public static void ReadLargeFile(IFileSystemWrapper fileSystem)
        {
            // Create the file
            byte[] buffer = new byte[1024 * 1024];
            var accessor = fileSystem.CreateFile("/a", DesiredAccess.Read, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            // Read file length in blocks and read till done
            bool result = accessor.GetFileLength(out ulong length, out errorCode);

            Assert.IsTrue(result);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            int fileLengthInBlocks = (int) ((long) length / buffer.Length);
            const int minFileBlocks = 20;

            Assert.IsTrue(fileLengthInBlocks >= minFileBlocks);

            for (int blockOffset = 0; blockOffset < fileLengthInBlocks; ++blockOffset)
            {
                bool readResult = accessor.Read(buffer, (uint)buffer.Length, out uint bytesRead, out errorCode);

                Assert.IsTrue(readResult);
                Assert.IsTrue(errorCode == ErrorCode.Success);
                Assert.IsTrue(bytesRead == buffer.Length);       // I only read full block lengths here so this holds
            }

            accessor.Dispose();
        }
    }
}