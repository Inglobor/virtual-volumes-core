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
    public class WriteFile : TestCaseBase
    {
        class PocketDimension : TestCaseBase
        {
            public string TestSpaceRoot { get; private set; }

            public string TestPayloadFile { get; private set; }
            public byte[] TestPayload { get; private set; }

            public PocketDimension()
            {
                TestSpaceRoot = $"{Path.GetTempPath()}\\VV_Tests\\IO\\{GetTestSpecificPath()}\\";

                if (Directory.Exists(TestSpaceRoot))
                {
                    Directory.Delete(TestSpaceRoot, true);
                }

                Directory.CreateDirectory(TestSpaceRoot);

                // Construct test content
                TestPayloadFile = $"{TestSpaceRoot}Source\\payload";
                TestPayload = CreatePayload(1024 * 64 + 7654);            // Larger than default cache size

                string dir = Path.GetDirectoryName(TestPayloadFile)!;

                Directory.CreateDirectory(dir);
                File.WriteAllBytes(TestPayloadFile, TestPayload);
            }
        }

        [TestSetup(PlatformTag = "[VV]", ContentPlatform = ContentSource.VV)]
        [SetupProvision($"{nameof(WriteFile)}+{nameof(PocketDimension)}")]
        public static VvApiContentAdapter ConstructVVWrapper()
        {
            PocketDimension tag = new();

            var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
               .WithEmptyLocalLayer()
               .WithTestCaseLogger()
               .WithTag(tag) as IInProcVolumeBuilder;

            var wrapper = builder
               .WithLocalStore(Stores.Factory.GetStore($"{tag.TestSpaceRoot}\\{GetTestSpecificPath()}"))
               .WithCacheBlockCount(8)
               .BuildInternalContentAdapter();

            // Push in test content
            {
                var accessor = wrapper.CreateFile("/a", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read | DesiredShare.Write, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);
                byte[] payload = tag.TestPayload;

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool writeResult = accessor.Write(payload, (uint)payload.Length, out uint bytesWritten, out result);

                Assert.IsTrue(writeResult == true);
                Assert.IsTrue(bytesWritten == payload.Length);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            return wrapper;
        }

        //[TestSetup(PlatformTag = "[NTFS]", Unique = true, ContentPlatform = ContentLayerPlatform.WinAPI)]
        //[SetupProvision($"{nameof(WriteFile)}+{nameof(PocketDimension)}")]
        //public static WinApiContentAdapter ConstructNtfsWrapper()
        //{
        //    PocketDimension tag = new();
        //    WinApiContentAdapter wrapper = new(GetTestSpecificPath(), tag: tag);

        //    File.Copy(tag.TestPayloadFile, $@"{wrapper.Root}\a");

        //    return wrapper;
        //}

        [TestSetup(Unique = true, ContentPlatform = ContentSource.PhysicalFileSystem)]
        [SetupProvision($"{nameof(WriteFile)}+{nameof(PocketDimension)}")]
        public static WinApiContentAdapter ConstructWinApiContentLayer()
        {
            PocketDimension tag = new();
            WinApiContentAdapter wrapper = new(GetTestSpecificPath(), tag: tag);

            File.Copy(tag.TestPayloadFile, Path.Combine(wrapper.Root, "a"));

            return wrapper;
        }

        //[TestSetup(Unique = true, ContentPlatform = ContentLayerPlatform.VV)]
        //[SetupProvision($"{nameof(WriteFile)}+{nameof(PocketDimension)}")]
        //public static VvApiContentAdapter ConstructVvApiContentLayer()
        //{
        //    PocketDimension tag = new();

        //    var wrapper = new SingularVolumeBuilder()
        //       .WithEmptyLocalLayer()
        //       .WithTestCaseLogger()
        //       .WithLocalStore(Stores.Factory.GetStore($"{tag.TestSpaceRoot}\\{GetTestSpecificPath()}"))
        //       .WithCacheBlockCount(8)
        //       .WithTag(tag)
        //       .BuildInternalContentAdapter();

        //    // Push in test content
        //    {
        //        var accessor = wrapper.CreateFile("/a", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read | DesiredShare.Write, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);
        //        byte[] payload = tag.TestPayload;

        //        Assert.IsNotNull(accessor);
        //        Assert.IsTrue(result == ErrorCode.Success);

        //        bool writeResult = accessor.Write(payload, (uint)payload.Length, out uint bytesWritten, out result);

        //        Assert.IsTrue(writeResult == true);
        //        Assert.IsTrue(bytesWritten == payload.Length);
        //        Assert.IsTrue(result == ErrorCode.Success);

        //        accessor.Dispose();
        //    }

        //    return wrapper;
        //}

        [TestCase(Label = "Base write test")]
        [SetupRequirement($"{nameof(WriteFile)}+{nameof(PocketDimension)}")]
        public static void WriteFileContent(IFileSystemWrapper fileSystem)
        {
            PocketDimension sideContent = (fileSystem.Tag as PocketDimension)!;

            var handle = fileSystem.CreateFile("/a", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode error);
            byte[] readBuffer = new byte[sideContent.TestPayload.Length + 1024];
            int readLength = sideContent.TestPayload.Length - 1024;

            Assert.IsTrue(error == ErrorCode.AlreadyExists);
            Assert.IsNotNull(handle);

            bool readResult = handle.Read(readBuffer, (uint)readLength, out uint bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.IsTrue(bytesRead == readLength);
            Assert.IsTrue(error == ErrorCode.Success);

            Assert.IsTrue(ByteArrayCompare(sideContent.TestPayload.AsSpan(0, (int)bytesRead), readBuffer.AsSpan(0, (int)bytesRead)));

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

            handle.Dispose();
        }
    }
}
