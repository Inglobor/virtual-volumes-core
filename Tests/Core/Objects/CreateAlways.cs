using Microsoft.VisualStudio.TestTools.UnitTesting;
using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests.Objects
{
    [TestClass()]
    public partial class CreateAlways : TestCaseBase
    {
        [TestCase(Label = "CreateAlways on file in read-only FS")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.NonWriteableWorkspace)]
        public static void CreateAlways_ReadOnlyFile_1(IFileSystemWrapper wrapper)
        {
            CreateAlways_ReadOnlyFile(wrapper);
        }

        [TestCase(Label = "CreateAlways on read-only file")]
        [SetupRequirement(SetupRequirements.File_ABC_Readonly)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CreateAlways_ReadOnlyFile(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

            Assert.IsTrue(accessor == null);
            Assert.IsTrue(result == ErrorCode.AccessDenied);
        }
        [TestCase(Label = "CreateAlways on non-existent file in writeable layer")]
        [SetupRequirement(SetupRequirements.Object_ABD, Inverse = true)]
        [SetupRequirement(SetupRequirements.Dir_AB)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CreateAlways_NewFile(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/d", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            accessor.Dispose();
        }

        [TestCase(Label = "CreateAlways on writeable file in writeable layer")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CreateAlways_ExistingFile(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.AlreadyExists);

            accessor.Dispose();
        }

        [TestMethod("[NTFS][N] CreateAlways on read-only file")]
        public void CreateAlways_ReadOnlyFile_NTFS()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                using var wrapper = WW.VV.Wrappers.NTFS.Factory.CreateWrapper_NTFS_File_ExistingReadOnly();

                CreateAlways_ReadOnlyFile(wrapper);
            }
        }
        [TestMethod(DisplayName = "[VV][N] CreateAlways on file in read-only layer")]
        public void CreateAlways_ReadOnlyFile_VV_1()
        {
            using var wrapper = WW.VV.Wrappers.VV.Factory.CreateWrapper_VV_Static_ABC();

            CreateAlways_ReadOnlyFile(wrapper);
        }
        [TestMethod(DisplayName = "[VV][N] CreateAlways on read-only file in writeable layer")]
        public void CreateAlways_ReadOnlyFile_VV_2()
        {
            using var wrapper = WW.VV.Wrappers.VV.Factory.CreateWrapper_VV_Writeable_ABC_Readonly();

            CreateAlways_ReadOnlyFile(wrapper);
        }
        [TestMethod(DisplayName = "[NTFS][P] CreateAlways on non-existent file in writeable layer")]
        public void CreateAlways_NewFile_NTFS()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                using var wrapper = WW.VV.Wrappers.NTFS.Factory.CreateWrapper_NTFS_File_Existing();

                CreateAlways_NewFile(wrapper);
            }
        }
        [TestMethod(DisplayName = "[NTFS][P] CreateAlways on writeable file in writeable layer")]
        public void CreateAlways_WriteableFile_NTFS()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                using var wrapper = WW.VV.Wrappers.NTFS.Factory.CreateWrapper_NTFS_File_Existing();

                CreateAlways_ExistingFile(wrapper);
            }
        }

        [TestMethod(DisplayName = "[VV][P] CreateAlways on non-existent file in writeable layer")]
        public void CreateAlways_NewFile_VV_1()
        {
            using var wrapper = WW.VV.Wrappers.VV.Factory.CreateWrapper_VV_Writeable_ABC();

            CreateAlways_NewFile(wrapper);
        }
        [TestMethod(DisplayName = "[VV][P] CreateAlways on writeable file in writeable layer")]
        public void CreateAlways_WriteableFile_VV_1()
        {
            using var wrapper = WW.VV.Wrappers.VV.Factory.CreateWrapper_VV_Writeable_ABC();

            CreateAlways_ExistingFile(wrapper);
        }
    }
}