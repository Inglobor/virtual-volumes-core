using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.NTFS;

namespace WW.VV.Core.Tests.Objects
{
    public class CoreTestBase: TestCaseBase
    {
        [TestSetup(PlatformTag = "[NTFS]", ContentPlatform = ContentSource.PhysicalFileSystem)]
        [SetupProvision(SetupRequirements.File_ABC)]
        [SetupProvision(SetupRequirements.File_ABC_Textual)]
        [SetupProvision(SetupRequirements.Dir_AB)]
        [SetupProvision(SetupRequirements.Content_ABX)]
        [SetupProvision(SetupRequirements.Directory_AF)]
        [SetupProvision(SetupRequirements.IsWinAPICompatible)]
        [SetupProvision(SetupRequirements.WriteableWorkspace)]
        public static WinApiContentAdapter CreateWrapper_NTFS_File_Existing()
        {
            var wrapper = new WinApiContentAdapter(GetTestSpecificPath());

            Directory.CreateDirectory(Path.Combine(wrapper.Root, "a"));
            Directory.CreateDirectory(Path.Combine(wrapper.Root, "a", "b"));
            File.WriteAllText(Path.Combine(wrapper.Root, "a", "b", "c"), "Test");

            Directory.CreateDirectory(Path.Combine(wrapper.Root, "a", "f"));

            return wrapper;
        }
    }
}
