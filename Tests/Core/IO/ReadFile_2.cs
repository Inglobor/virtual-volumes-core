using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;

using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Api.Tests.Factories;
using WW.VV.Api.InProc;
using WW.VV.Wrappers.NTFS;
using WW.VV.Wrappers.VV;

namespace WW.VV.Core.Tests.IO
{
    /// <summary>
    /// Test case working with larger-than-cache content & "more advanced" features.
    /// </summary>
    [TestClass]
    public class ReadFile_2: TestCaseBase
    {
        class PocketDimension : TestCaseBase
        {
            public string TestSpaceRoot { get; private set; }

            public string TestPayloadFile { get; private set; }
            public byte[] TestPayload { get; private set; }

            public PocketDimension()
            {
                TestSpaceRoot = Path.Combine(Path.GetTempPath(), "VV_Debug", "Construction") + GetTestSpecificPath();

                if (Directory.Exists(TestSpaceRoot))
                {
                    Directory.Delete(TestSpaceRoot, true);
                }

                Directory.CreateDirectory(TestSpaceRoot);

                // Construct test content
                TestPayloadFile = Path.Combine(TestSpaceRoot, "Source", "payload");
                TestPayload = CreatePayload(1024 * 1024 * 16 + 7654);            // Larger than default cache size

                string dir = Path.GetDirectoryName(TestPayloadFile)!;

                Directory.CreateDirectory(dir);
                File.WriteAllBytes(TestPayloadFile, TestPayload);
            }
        }

        [TestSetup(PlatformTag = "[VV]", ContentPlatform = ContentSource.VV)]
        [SetupProvision($"{nameof(ReadFile_2)}+{nameof(PocketDimension)}")]
        public static VvApiContentAdapter ConstructVVWrapper()
        {
            PocketDimension tag = new();

            var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
               .WithStaticLayer("cfg1", "/a/b",
                    new VV.Layers.Static.DirConfigurationBuilder()
                    .WithSelf("", 1)
                    .WithExternalFile("c", 2, tag.TestPayloadFile)
                    .Construct())
               .WithTestCaseLogger()
               .WithTestCaseStorageRoot()
               .WithTag(tag) as IInProcVolumeBuilder;

            return builder
               .BuildInternalContentAdapter();
        }

        [TestSetup(PlatformTag = "[NTFS]", ContentPlatform = ContentSource.PhysicalFileSystem)]
        [SetupProvision($"{nameof(ReadFile_2)}+{nameof(PocketDimension)}")]
        public static WinApiContentAdapter ConstructNtfsWrapper()
        {
            PocketDimension tag = new();
            WinApiContentAdapter wrapper = new(GetTestSpecificPath(), tag: tag);

            Directory.CreateDirectory(Path.Combine(wrapper.Root, "a", "b"));
            File.Copy(tag.TestPayloadFile, Path.Combine(wrapper.Root, "a", "b", "c"));

            return wrapper;
        }

        [TestCase(Label = "Read")]
        [SetupRequirement($"{nameof(ReadFile_2)}+{nameof(PocketDimension)}")]
        public static void ReadFileContent(IFileSystemWrapper fileSystem)
        {
            PocketDimension sideContent = (fileSystem.Tag as PocketDimension)!;
            using var handle = fileSystem.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode error);

            Assert.IsTrue(error == ErrorCode.AlreadyExists);
            Assert.IsNotNull(handle);

            byte[] readBuffer = new byte[sideContent.TestPayload.Length + 1024];
            int readLength = sideContent.TestPayload.Length - 1024;

            bool readResult = handle.Read(readBuffer, (uint)readLength, out uint bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == readLength);
            Assert.IsTrue(error == ErrorCode.Success);

            Assert.IsTrue(ByteArrayCompare(sideContent.TestPayload.AsSpan(0, (int)bytesRead), readBuffer.AsSpan(0, (int) bytesRead)));

            readResult = handle.Read(readBuffer, (uint)readLength, out bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == 1024);
            Assert.IsTrue(error == ErrorCode.Success);

            Assert.IsTrue(ByteArrayCompare(sideContent.TestPayload.AsSpan(readLength, (int)bytesRead), readBuffer.AsSpan(0, (int)bytesRead)));

            readResult = handle.Read(readBuffer, (uint)readLength, out bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == 0);
            Assert.IsTrue(error == ErrorCode.Success);

            bool opResult = handle.Seek(-8192, MoveMethod.FILE_CURRENT, out error);

            Assert.IsTrue(opResult);
            Assert.IsTrue(error == ErrorCode.Success);

            readResult = handle.Read(readBuffer, (uint)readBuffer.Length, out bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == 8192);
            Assert.IsTrue(error == ErrorCode.Success);

            Assert.IsTrue(ByteArrayCompare(sideContent.TestPayload.AsSpan(sideContent.TestPayload.Length - 8192, (int)bytesRead), readBuffer.AsSpan(0, (int)bytesRead)));
        }
        [TestCase(Label = "Read")]
        [SetupRequirement($"{nameof(ReadFile_2)}+{nameof(PocketDimension)}")]
        public static void ReadFileEnd(IFileSystemWrapper fileSystem)
        {
            var handle = fileSystem.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode error);

            Assert.IsTrue(error == ErrorCode.AlreadyExists);
            Assert.IsNotNull(handle);

            bool opResult = handle.Seek(0, MoveMethod.FILE_END, out error);

            Assert.IsTrue(opResult);
            Assert.IsTrue(error == ErrorCode.Success);

            byte[] readBuffer = new byte[1024];
            int readLength = 1024;

            bool readResult = handle.Read(readBuffer, (uint)readLength, out uint bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == 0);
            Assert.IsTrue(error == ErrorCode.Success);

            bool readResult1 = handle.ReadLowLevel(readBuffer, (uint)readLength, out uint bytesRead1, out error);

            Assert.IsTrue(readResult1);
            Assert.IsTrue(bytesRead1 == 0);
            Assert.IsTrue(error == ErrorCode.HandleEof);

            handle.Dispose();
        }
    }
}
