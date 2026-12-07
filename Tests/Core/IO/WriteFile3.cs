using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;

using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests.IO
{
    class PocketDimension_WriteFile3 : TestCaseBase
    {
        public string TestSpaceRoot { get; private set; }

        public byte[] TestPayload { get; private set; }
        public byte[] TestVerifyPayload { get; private set; }
        public byte[] TestVerifyPayload2 { get; private set; }

        public PocketDimension_WriteFile3()
        {
            TestSpaceRoot = $"{Path.GetTempPath()}\\VV_Tests\\IO\\{GetTestSpecificPath()}\\";

            if (Directory.Exists(TestSpaceRoot))
            {
                Directory.Delete(TestSpaceRoot, true);
            }

            Directory.CreateDirectory(TestSpaceRoot);

            // Construct test content
            TestPayload = new byte[1024 * 64 + 7654];            // Larger than default cache size
            TestVerifyPayload = TestPayload.ToArray();

            for (int index = 0; index < TestVerifyPayload.Length; index += 3)
            {
                TestVerifyPayload[index] = (byte)'.';
            }

            TestVerifyPayload2 = TestPayload.ToArray();

            for (int index = 0; index < TestVerifyPayload2.Length; index += 8197)
            {
                TestVerifyPayload2[index] = (byte)'.';
            }
        }
    }

    /// <summary>
    /// Test cases working with larger-than-cache content & "more advanced" features.
    /// </summary>
    [TestClass]
    public class WriteFile3 : TestCaseBase
    {
        [TestCase(Label = "Writes with interleaving short undefined segments on new file")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void WriteFileContent(IFileSystemWrapper fileSystem)
        {
            PocketDimension_WriteFile3 sideContent = new();

            var handle = fileSystem.CreateFile("/a", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode error);

            Assert.IsNotNull(handle);
            Assert.IsTrue(error == ErrorCode.Success);

            byte[] dotBuffer = new byte[] { (byte)'.' };
            int endOffset = 0;

            for (int index = 0; index < sideContent.TestPayload.Length; index += 3)
            {
                bool seekResult = handle.Seek(index, MoveMethod.FILE_BEGIN, out error);

                Assert.IsTrue(seekResult);
                Assert.IsTrue(error == ErrorCode.Success);

                bool writeResult = handle.Write(dotBuffer, (uint)dotBuffer.Length, out uint bytesWritten, out error);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(bytesWritten == 1);
                Assert.IsTrue(error == ErrorCode.Success);

                endOffset = index + dotBuffer.Length;
            }

            bool seekResult2 = handle.Seek(0, MoveMethod.FILE_BEGIN, out error);

            Assert.IsTrue(seekResult2);
            Assert.IsTrue(error == ErrorCode.Success);

            byte[] readBuffer = new byte[sideContent.TestPayload.Length + 1024];
            int readLength = sideContent.TestPayload.Length + 10;

            bool readResult = handle.Read(readBuffer, (uint)readLength, out uint bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == endOffset);
            Assert.IsTrue(error == ErrorCode.Success);

            Assert.IsTrue(ByteArrayMatch(sideContent.TestVerifyPayload.AsSpan(0, (int)bytesRead), readBuffer.AsSpan(0, (int)bytesRead)));

            handle.Dispose();
        }

        [TestCase(Label = "Writes with interleaving long undefined segments on new file")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void WriteFileContent2(IFileSystemWrapper fileSystem)
        {
            PocketDimension_WriteFile3 sideContent = new();

            var handle = fileSystem.CreateFile("/a", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode error);

            Assert.IsNotNull(handle);
            Assert.IsTrue(error == ErrorCode.Success);

            byte[] dotBuffer = new byte[] { (byte)'.' };
            int endOffset = 0;

            for (int index = 0; index < sideContent.TestPayload.Length; index += 8197)
            {
                bool seekResult = handle.Seek(index, MoveMethod.FILE_BEGIN, out error);

                Assert.IsTrue(seekResult);
                Assert.IsTrue(error == ErrorCode.Success);

                bool writeResult = handle.Write(dotBuffer, (uint)dotBuffer.Length, out uint bytesWritten, out error);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(bytesWritten == 1);
                Assert.IsTrue(error == ErrorCode.Success);

                endOffset = index + dotBuffer.Length;
            }

            bool seekResult2 = handle.Seek(0, MoveMethod.FILE_BEGIN, out error);

            Assert.IsTrue(seekResult2);
            Assert.IsTrue(error == ErrorCode.Success);

            byte[] readBuffer = new byte[sideContent.TestPayload.Length + 1024];
            int readLength = sideContent.TestPayload.Length + 10;

            bool readResult = handle.Read(readBuffer, (uint)readLength, out uint bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == endOffset);
            Assert.IsTrue(error == ErrorCode.Success);

            Assert.IsTrue(ByteArrayMatch(sideContent.TestVerifyPayload2.AsSpan(0, (int)bytesRead), readBuffer.AsSpan(0, (int)bytesRead)));

            handle.Dispose();
        }
    }
}
