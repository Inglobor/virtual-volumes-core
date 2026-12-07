using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.VV;
using WW.VV.Api.Tests.Factories;
using WW.VV.Api.InProc;
using WW.VV.Wrappers.NTFS;

namespace WW.VV.Core.Tests.Layers
{
    [TestClass]
    public partial class Instantiation: TestCaseBase
    {
        class PocketDimension : TestCaseBase
        {
            public string TestSpaceRoot { get; private set; }
            public string TestPayloadBaseFile { get; private set; }
            public byte[] TestPayloadBase { get; private set; }

            public PocketDimension()
            {
                TestSpaceRoot = Path.Combine(Path.GetTempPath(), "VV_Tests", "IO") + GetTestSpecificPath();

                if (Directory.Exists(TestSpaceRoot))
                {
                    Directory.Delete(TestSpaceRoot, true);
                }

                Directory.CreateDirectory(TestSpaceRoot);

                // Construct test content
                TestPayloadBaseFile = Path.Combine(TestSpaceRoot, "Source", "payload_base");
                TestPayloadBase = CreatePayload(1022 * 1024);            // Larger than default cache size

                string dir = Path.GetDirectoryName(TestPayloadBaseFile)!;

                Directory.CreateDirectory(dir);

                File.WriteAllBytes(TestPayloadBaseFile, TestPayloadBase);
            }
        }

        [TestSetup(PlatformTag = "[VV]", Unique = true, ContentPlatform = ContentSource.VV)]
        [SetupProvision($"{nameof(Instantiation)}+{nameof(PocketDimension)}")]
        public static VvApiContentAdapter ConstructVVWrapper()
        {
            PocketDimension tag = new();

            var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
               .WithEmptyLocalLayer()
               .WithStaticLayer("cfg1", "",
                    new VV.Layers.Static.DirConfigurationBuilder()
                    .WithSelf("", 1)
                    .WithExternalFile("a", 2, tag.TestPayloadBaseFile)
                    .Construct())
               .WithTestCaseLogger() as IInProcVolumeBuilder;

            return builder
               .WithLocalStore(Stores.Factory.GetStore(tag.TestSpaceRoot + GetTestSpecificPath()))
               .BuildInternalContentAdapter();
        }

        [TestSetup(PlatformTag = "[NTFS]", ContentPlatform = ContentSource.PhysicalFileSystem)]
        [SetupProvision($"{nameof(Instantiation)}+{nameof(PocketDimension)}")]
        public static WinApiContentAdapter ConstructWinApiLayer()
        {
            PocketDimension tag = new();
            WinApiContentAdapter wrapper = new(GetTestSpecificPath(), tag: tag);

            File.Copy(tag.TestPayloadBaseFile, Path.Combine(wrapper.Root, "a"));

            return wrapper;
        }

        [TestCase(Label = "Instantiate a file")]
        [SetupRequirement($"{nameof(Instantiation)}+{nameof(PocketDimension)}")]
        public static void Instantiate(IFileSystemWrapper fileSystem)
        {
            var accessor = fileSystem.CreateFile("/a", DesiredAccess.GenericWrite | DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode error);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(error == ErrorCode.Success);

            accessor.Dispose();
        }
    }
}
