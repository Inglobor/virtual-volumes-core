using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;

using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Api.Tests.Factories;
using WW.VV.Api.InProc;
using WW.VV.Wrappers.VV;
using WW.VV.Wrappers.NTFS;

namespace WW.VV.Core.Tests.IO
{
    /// <summary>
    /// Test case working with larger-than-cache content & "more advanced" features.
    /// </summary>
    [TestClass]
    public class ReadFile_3: TestCaseBase
    {
        class PocketDimension : TestCaseBase
        {
            public string TestSpaceRoot { get; private set; }

            public string TestPayloadFile { get; private set; }
            public byte[] TestPayload { get; private set; }

            public PocketDimension()
            {
                TestSpaceRoot = $"{Path.GetTempPath()}\\VV_Debug\\Construction{GetTestSpecificPath()}";

                if (Directory.Exists(TestSpaceRoot))
                {
                    Directory.Delete(TestSpaceRoot, true);
                }

                Directory.CreateDirectory(TestSpaceRoot);

                // Construct test content
                TestPayloadFile = $"{TestSpaceRoot}Source\\payload";
                TestPayload = CreatePayload(1043);

                string dir = Path.GetDirectoryName(TestPayloadFile)!;

                Directory.CreateDirectory(dir);
                File.WriteAllBytes(TestPayloadFile, TestPayload);
            }
        }

        [TestSetup(PlatformTag = "[VV]", ContentPlatform = ContentSource.VV)]
        [SetupProvision($"{nameof(ReadFile_3)}+{nameof(PocketDimension)}")]
        public static VvApiContentAdapter ConstructVVWrapper()
        {
            PocketDimension tag = new();

            var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
               .WithEmptyLocalLayer()
               .WithTestCaseLogger()
               .WithTestCaseStorageRoot() as IInProcVolumeBuilder;

            return builder
               .BuildInternalContentAdapter();
        }

        [TestSetup(PlatformTag = "[NTFS]", ContentPlatform = ContentSource.PhysicalFileSystem)]
        [SetupProvision($"{nameof(ReadFile_3)}+{nameof(PocketDimension)}")]
        public static WinApiContentAdapter ConstructNtfsWrapper()
        {
            PocketDimension tag = new();
            WinApiContentAdapter wrapper = new(GetTestSpecificPath(), tag: tag);

            return wrapper;
        }

        [TestCase(Label = "Read beyond end")]
        [SetupRequirement($"{nameof(ReadFile_3)}+{nameof(PocketDimension)}")]
        public static void ReadBeyondFileEnd(IFileSystemWrapper fileSystem)
        {
            // Construct test content
            byte[] testPayload2 = CreatePayload(1043);
            var handle = fileSystem.CreateFile("/a", DesiredAccess.Read | DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode error);

            Assert.IsTrue(error == ErrorCode.Success);
            Assert.IsNotNull(handle);

            bool writeResult = handle.Write(testPayload2, (uint) testPayload2.Length, out uint bytesWritten, out error);

            Assert.IsTrue(writeResult);
            Assert.IsTrue(error == ErrorCode.Success);
            Assert.IsTrue(bytesWritten == 1043);

            byte[] readBuffer = new byte[4096];
            int readLength = 4096;

            bool seekResult = handle.Seek(1044, MoveMethod.FILE_BEGIN, out error);

            Assert.IsTrue(seekResult);
            Assert.IsTrue(error == ErrorCode.Success);

            bool readResult = handle.Read(readBuffer, (uint)readLength, out uint bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == 0);
            Assert.IsTrue(error == ErrorCode.Success);

            handle.Dispose();
        }
    }
}
