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
    /// Simple read test on small data.
    /// </summary>
    [TestClass]
    public class ReadFile: TestCaseBase
    {
        class PocketDimension : TestCaseBase
        {
            public string TestSpaceRoot { get; private set; }

            public string TestPayloadFile { get; private set; }
            public byte[] TestPayload { get; private set; }

            public PocketDimension()
            {
                string testSpaceRootSuffix = GetTestSpecificPath();
                System.Diagnostics.Debug.Assert(testSpaceRootSuffix != null);

                TestSpaceRoot = Path.Combine(Path.GetTempPath(), "VV_Debug", "Init") + testSpaceRootSuffix;

                if (testSpaceRootSuffix != null)
                {
                    TestSpaceRoot += testSpaceRootSuffix;
                }

                if (Directory.Exists(TestSpaceRoot))
                {
                    Directory.Delete(TestSpaceRoot, true);
                }

                Directory.CreateDirectory(TestSpaceRoot);

                // Construct test content
                TestPayloadFile = Path.Combine(TestSpaceRoot, "Source", "payload");
                TestPayload = CreatePayload(1024);

                string dir = Path.GetDirectoryName(TestPayloadFile)!;

                Directory.CreateDirectory(dir);
                File.WriteAllBytes(TestPayloadFile, TestPayload);
            }
        }

        [TestSetup(PlatformTag = "[VV]", ContentPlatform = ContentSource.VV)]
        [SetupProvision($"{nameof(ReadFile)}+{nameof(PocketDimension)}")]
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
        [SetupProvision($"{nameof(ReadFile)}+{nameof(PocketDimension)}")]
        public static WinApiContentAdapter ConstructNtfsWrapper()
        {
            PocketDimension tag = new();
            WinApiContentAdapter wrapper = new(GetTestSpecificPath(), tag: tag);

            Directory.CreateDirectory(Path.Combine(wrapper.Root, "a", "b"));
            File.Copy(tag.TestPayloadFile, Path.Combine(wrapper.Root, "a", "b", "c"));

            return wrapper;
        }

        [TestCase(Label = "Read file")]
        [SetupRequirement($"{nameof(ReadFile)}+{nameof(PocketDimension)}")]
        public static void ReadFileContent(IFileSystemWrapper fileSystem)
        {
            PocketDimension sideContent = (fileSystem.Tag as PocketDimension)!;
            var handle = fileSystem.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode error);

            Assert.IsNotNull(handle, $"[{fileSystem.ID}] Handle should be valid here, error code is '{error}'");

            byte[] readBuffer = new byte[sideContent.TestPayload.Length + 1024];
            bool readResult = handle.Read(readBuffer, (uint) readBuffer.Length, out uint bytesRead, out error);

            handle.Dispose();

            Assert.IsTrue(readResult);
            Assert.IsTrue(error == ErrorCode.Success);
            Assert.IsTrue(bytesRead == sideContent.TestPayload.Length);

            Assert.IsTrue(ByteArrayCompare(sideContent.TestPayload, readBuffer.AsSpan(0, (int) bytesRead)));
        }
        
        [TestCase(Label = "Read directory")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native, Description = "Linux does not allow direct dir handle reads.")]
        [SetupRequirement($"{nameof(ReadFile)}+{nameof(PocketDimension)}")]
        public static void ReadDirectoryContent(IFileSystemWrapper fileSystem)
        {
            PocketDimension sideContent = (fileSystem.Tag as PocketDimension)!;
            var handle = fileSystem.CreateFile("/a/b", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode error);

            Assert.IsNotNull(handle, $"[{fileSystem.ID}] Handle should be valid here, error code is '{error}'");

            byte[] readBuffer = new byte[sideContent.TestPayload.Length + 1024];
            bool readResult = handle.Read(readBuffer, (uint)readBuffer.Length, out uint bytesRead, out error);

            handle.Dispose();

            Assert.IsFalse(readResult);
            Assert.IsTrue(bytesRead == 0);

            Assert.IsTrue(error == ErrorCode.InvalidFunction || error == ErrorCode.InvalidParameter);
        }
    }
}
