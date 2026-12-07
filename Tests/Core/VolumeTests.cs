using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Tests.Common;

using WW.VV.Wrappers.NTFS;

namespace WW.VV.Core.Tests
{
    [TestClass()]
    public partial class VolumeTests: TestCaseBase
    {
        private static NtfsFileSystemWrapper CreateWrapper_NTFS_VolumeTest()
        {
            var wrapper = new NtfsFileSystemWrapper($"\\{GetTestSpecificPath()}");

            Directory.CreateDirectory($"{wrapper.Root}\\a");
            Directory.CreateDirectory($"{wrapper.Root}\\a\\b");
            File.WriteAllText($"{wrapper.Root}\\a\\b\\c", "Test");

            return wrapper;
        }
        private static NtfsFileSystemWrapper CreateWrapper_NTFS_HandleCollisions_File()
        {
            var wrapper = new NtfsFileSystemWrapper(GetTestSpecificPath());

            Directory.CreateDirectory($"{wrapper.Root}\\a");
            Directory.CreateDirectory($"{wrapper.Root}\\a\\b");
            File.WriteAllText($"{wrapper.Root}\\a\\b\\c", "Test");

            File.SetAttributes($"{wrapper.Root}\\a\\b\\c", FileAttributes.ReadOnly);

            return wrapper;
        }

        [TestMethod("[NTFS][P] Arbitrary operations (1)")]
        public void VolumeTests_NTFS_GeneralIO_1()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                using var wrapper = CreateNtfsWrapper_FileOperation();

                VolumeTest_LocalLayer_GeneralIOImpl(wrapper);
            }
        }
        [TestMethod("[VV][P] Arbitrary operations (1)")]
        public void VolumeTests_VV_GeneralIO_1()
        {
            using var wrapper = CreateWrapper_VV_WriteLayer_Simple();

            VolumeTest_LocalLayer_GeneralIOImpl(wrapper);
        }

        private static NtfsFileSystemWrapper CreateNtfsWrapper_FileOperation()
        {
            return new NtfsFileSystemWrapper(GetTestSpecificPath());
        }
    }
}