using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;

using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.VV;
using WW.VV.Api.Tests.Factories;
using WW.VV.Api.InProc;
using WW.VV.Wrappers.NTFS;

namespace WW.VV.Core.Tests.IO
{
    /// <summary>
    /// Test case working with larger-than-cache content & "more advanced" features.
    /// </summary>
    [TestClass]
    public class WriteFile2 : TestCaseBase
    {
        class PocketDimension : TestCaseBase
        {
            public string TestSpaceRoot { get; private set; }

            public string TestPayloadFile { get; private set; }
            public byte[] TestPayload { get; private set; }
            public byte[] TestVerifyPayload { get; private set; }

            public PocketDimension()
            {
                TestSpaceRoot = Path.Combine(Path.GetTempPath(), "VV_Tests", "IO") + GetTestSpecificPath();

                if (Directory.Exists(TestSpaceRoot))
                {
                    Directory.Delete(TestSpaceRoot, true);
                }

                Directory.CreateDirectory(TestSpaceRoot);

                // Construct test content
                TestPayloadFile = Path.Combine(TestSpaceRoot, "Source", "payload");
                TestPayload = CreatePayload(1024 * 64 + 7654);            // Larger than default cache size

                string dir = Path.GetDirectoryName(TestPayloadFile)!;

                Directory.CreateDirectory(dir);
                File.WriteAllBytes(TestPayloadFile, TestPayload);

                TestVerifyPayload = TestPayload.ToArray();

                for (int index = 0; index < TestVerifyPayload.Length; index += 3)
                {
                    TestVerifyPayload[index] = (byte)'.';
                }

                // TODO: Hack!
                File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "c16n.byte"), TestVerifyPayload);
            }
        }

        [TestCase(Label = "Writes with interleaving undefined segments on existing file, using 'OpenExisting' disposition")]
        [SetupRequirement($"{nameof(WriteFile2)}+{nameof(PocketDimension)}")]
        public static void WriteFileContent(IFileSystemWrapper fileSystem)
        {
            PocketDimension sideContent = (fileSystem.Tag as PocketDimension)!;

            var handle = fileSystem.CreateFile("/a", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode error);

            Assert.IsNotNull(handle);
            Assert.IsTrue(error == ErrorCode.Success);

            byte[] dotBuffer = new byte[] { (byte)'.' };

            for (int index = 0; index < sideContent.TestPayload.Length; index += 3)
            {
                bool seekResult = handle.Seek(index, MoveMethod.FILE_BEGIN, out error);

                Assert.IsTrue(seekResult);
                Assert.IsTrue(error == ErrorCode.Success);

                bool writeResult = handle.Write(dotBuffer, (uint)dotBuffer.Length, out uint bytesWritten, out error);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(bytesWritten == 1);
                Assert.IsTrue(error == ErrorCode.Success);
            }

            bool seekResult2 = handle.Seek(0, MoveMethod.FILE_BEGIN, out error);

            Assert.IsTrue(seekResult2);
            Assert.IsTrue(error == ErrorCode.Success);

            byte[] readBuffer = new byte[sideContent.TestPayload.Length + 1024];
            int readLength = sideContent.TestPayload.Length + 10;

            bool readResult = handle.Read(readBuffer, (uint)readLength, out uint bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == sideContent.TestPayload.Length);
            Assert.IsTrue(error == ErrorCode.Success);

            Assert.IsTrue(ByteArrayMatch(sideContent.TestVerifyPayload.AsSpan(0, (int)bytesRead), readBuffer.AsSpan(0, (int)bytesRead)));

            handle.Dispose();
        }

        [TestCase(Label = "Writes with interleaving undefined segments on existing file, using 'OpenAlways' disposition")]
        [SetupRequirement($"{nameof(WriteFile2)}+{nameof(PocketDimension)}")]
        public static void WriteFileContent2(IFileSystemWrapper fileSystem)
        {
            PocketDimension sideContent = (fileSystem.Tag as PocketDimension)!;

            var handle = fileSystem.CreateFile("/a", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode error);

            Assert.IsTrue(error == ErrorCode.AlreadyExists);
            Assert.IsNotNull(handle);

            byte[] dotBuffer = new byte[] { (byte)'.' };

            for (int index = 0; index < sideContent.TestPayload.Length; index += 3)
            {
                bool seekResult = handle.Seek(index, MoveMethod.FILE_BEGIN, out error);

                Assert.IsTrue(seekResult);
                Assert.IsTrue(error == ErrorCode.Success);

                bool writeResult = handle.Write(dotBuffer, (uint)dotBuffer.Length, out uint bytesWritten, out error);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(bytesWritten == 1);
                Assert.IsTrue(error == ErrorCode.Success);
            }

            bool seekResult2 = handle.Seek(0, MoveMethod.FILE_BEGIN, out error);

            Assert.IsTrue(seekResult2);
            Assert.IsTrue(error == ErrorCode.Success);

            byte[] readBuffer = new byte[sideContent.TestPayload.Length + 1024];
            int readLength = sideContent.TestPayload.Length + 10;

            bool readResult = handle.Read(readBuffer, (uint)readLength, out uint bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == sideContent.TestPayload.Length);
            Assert.IsTrue(error == ErrorCode.Success);

            Assert.IsTrue(ByteArrayCompare(sideContent.TestVerifyPayload.AsSpan(0, (int)bytesRead), readBuffer.AsSpan(0, (int)bytesRead)));

            handle.Dispose();
        }

        [TestCase(Label = "Writes with interleaving undefined segments on existing file, using 'OpenAlways' disposition")]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void WriteFileContent_Overwrite(IFileSystemWrapper fileSystem)
        {
            var handle = fileSystem.CreateFile("/e", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode error);

            Assert.IsTrue(error == ErrorCode.Success);
            Assert.IsNotNull(handle);

            byte[] testPayload1 = new byte[10];
            byte[] testPayload2 = new byte[100];

            bool firstWriteResult = handle.Write(testPayload1, (uint) testPayload1.Length, out uint firstWrite, out error);

            Assert.IsTrue(firstWriteResult);
            Assert.IsTrue(firstWrite == 10);
            Assert.IsTrue(error == ErrorCode.Success);

            handle.Dispose();

            {
                handle = fileSystem.CreateFile("/e", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out error);

                Assert.IsTrue(error == ErrorCode.Success);
                Assert.IsNotNull(handle);

                bool secondWriteResult = handle.Write(testPayload2, (uint)testPayload2.Length, out uint secondWrite, out error);

                Assert.IsTrue(secondWriteResult);
                Assert.IsTrue(secondWrite == testPayload2.Length);
                Assert.IsTrue(error == ErrorCode.Success);

                handle.Dispose();
            }

            {
                handle = fileSystem.CreateFile("/e", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out error);

                Assert.IsTrue(error == ErrorCode.Success);
                Assert.IsNotNull(handle);

                bool secondWriteResult = handle.Write(testPayload1, (uint)testPayload1.Length, out uint secondWrite, out error);

                Assert.IsTrue(secondWriteResult);
                Assert.IsTrue(secondWrite == testPayload1.Length);
                Assert.IsTrue(error == ErrorCode.Success);

                handle.Dispose();
            }

            {
                handle = fileSystem.CreateFile("/e", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out error);

                Assert.IsTrue(error == ErrorCode.Success);
                Assert.IsNotNull(handle);

                bool secondWriteResult = handle.GetFileLength(out ulong length, out error);

                Assert.IsTrue(secondWriteResult);
                Assert.IsTrue(length == (ulong) testPayload1.Length);
                Assert.IsTrue(error == ErrorCode.Success);

                handle.Dispose();
            }
        }

        [TestCase(Label = "Writes with interleaving undefined segments on existing file, using 'OpenAlways' disposition")]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void WriteFileContent_Overwrite2(IFileSystemWrapper fileSystem)
        {
            var handle = fileSystem.CreateFile("/e", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode error);

            Assert.IsTrue(error == ErrorCode.Success);
            Assert.IsNotNull(handle);

            byte[] testPayload1 = new byte[10];
            byte[] testPayload2 = new byte[100];

            bool firstWriteResult = handle.Write(testPayload1, (uint)testPayload1.Length, out uint firstWrite, out error);

            Assert.IsTrue(firstWriteResult);
            Assert.IsTrue(firstWrite == 10);
            Assert.IsTrue(error == ErrorCode.Success);

            handle.Dispose();

            {
                handle = fileSystem.CreateFile("/e", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out error);

                Assert.IsTrue(error == ErrorCode.Success);
                Assert.IsNotNull(handle);

                bool secondWriteResult = handle.Write(testPayload2, (uint)testPayload2.Length, out uint secondWrite, out error);

                Assert.IsTrue(secondWriteResult);
                Assert.IsTrue(secondWrite == testPayload2.Length);
                Assert.IsTrue(error == ErrorCode.Success);

                handle.Dispose();
            }

            {
                handle = fileSystem.CreateFile("/e", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out error);

                Assert.IsTrue(error == ErrorCode.Success);
                Assert.IsNotNull(handle);

                bool secondWriteResult = handle.SetFileLength((uint)testPayload1.Length, out error);

                Assert.IsTrue(secondWriteResult);
                Assert.IsTrue(error == ErrorCode.Success);

                handle.Dispose();
            }

            {
                handle = fileSystem.CreateFile("/e", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out error);

                Assert.IsTrue(error == ErrorCode.Success);
                Assert.IsNotNull(handle);

                bool secondWriteResult = handle.GetFileLength(out ulong length, out error);

                Assert.IsTrue(secondWriteResult);
                Assert.IsTrue(length == (ulong)testPayload1.Length);
                Assert.IsTrue(error == ErrorCode.Success);

                handle.Dispose();
            }
        }
        [TestSetup(PlatformTag = "[NTFS]", Unique = true, ContentPlatform = ContentSource.PhysicalFileSystem)]
        [SetupProvision($"{nameof(WriteFile2)}+{nameof(PocketDimension)}")]
        public static WinApiContentAdapter ConstructNtfsWrapper()
        {
            PocketDimension tag = new();
            WinApiContentAdapter wrapper = new(GetTestSpecificPath(), tag: tag);

            File.Copy(tag.TestPayloadFile, Path.Combine(wrapper.Root, "a"));

            return wrapper;
        }
        [TestSetup(PlatformTag = "[VV]", ContentPlatform = ContentSource.VV)]
        [SetupProvision($"{nameof(WriteFile2)}+{nameof(PocketDimension)}")]
        public static VvApiContentAdapter ConstructVVWrapper()
        {
            PocketDimension tag = new();

            var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
               .WithEmptyLocalLayer()
               .WithStaticLayer("cfg1", "",
                    new VV.Layers.Static.DirConfigurationBuilder()
                    .WithSelf("", 1)
                    .WithExternalFile("a", 2, tag.TestPayloadFile)
                    .Construct())
               .WithTestCaseLogger()
               .WithTag(tag) as IInProcVolumeBuilder;

            return builder
               .WithLocalStore(Stores.Factory.GetStore(tag.TestSpaceRoot + GetTestSpecificPath()))
               .WithCacheBlockCount(8)
               .BuildInternalContentAdapter();
        }
    }
}
