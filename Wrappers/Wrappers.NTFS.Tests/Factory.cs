using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Wrappers.NTFS
{
    public static class Factory
    {
        [TestSetup(Description = "Created minimal wrapper with no pre-existing content", PlatformTag = "[NTFS]", ContentPlatform = ContentSource.PhysicalFileSystem)]
        [SetupProvision(SetupRequirements.EmptyWorkspace)]
        [SetupProvision(SetupRequirements.WriteableWorkspace)]
        [SetupProvision(SetupRequirements.IsWinAPICompatible)]
        public static NtfsFileSystemWrapper CreateMinimalWrapper()
        {
            return new NtfsFileSystemWrapper(TestCaseBase.GetTestSpecificPath());
        }

        [TestSetup(PlatformTag = "[NTFS]")]
        [SetupProvision(SetupRequirements.File_ABC)]
        [SetupProvision(SetupRequirements.File_ABC_Textual)]
        [SetupProvision(SetupRequirements.WriteableWorkspace)]
        [SetupProvision(SetupRequirements.IsWinAPICompatible)]
        public static NtfsFileSystemWrapper CreateWrapper_NTFS_File_Existing()
        {
            var wrapper = new NtfsFileSystemWrapper(TestCaseBase.GetTestSpecificPath());

            Directory.CreateDirectory(Path.Combine(wrapper.Root, "a"));
            Directory.CreateDirectory(Path.Combine(wrapper.Root, "a", "b"));
            File.WriteAllText(Path.Combine(wrapper.Root, "a", "b", "c"), "Test");

            return wrapper;
        }

        [TestSetup(PlatformTag = "[NTFS]")]
        [SetupProvision(SetupRequirements.File_ABC_Readonly)]
        [SetupProvision(SetupRequirements.WriteableWorkspace)]
        [SetupProvision(SetupRequirements.IsWinAPICompatible)]
        public static NtfsFileSystemWrapper CreateWrapper_NTFS_File_ExistingReadOnly()
        {
            var wrapper = CreateWrapper_NTFS_File_Existing();

            File.SetAttributes(Path.Combine(wrapper.Root, "a", "b", "c"), FileAttributes.ReadOnly);

            return wrapper;
        }
    }
}