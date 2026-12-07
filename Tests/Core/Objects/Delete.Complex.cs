using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.NTFS;

namespace WW.VV.Core.Tests.Objects
{
    public partial class Delete : TestCaseBase
    {
//Complex:
// Implement those once I have enumeration in API
//- Enumerate file after successfull deletion
//- Enumerate file after successfull deletion and re-creation
//- Work with file declared as deleted in static layer

        [TestMethod("[NTFS][P] Delete on existing file & re-create")]
        public void DeleteAndRecreate_AccessibleFile_NTFS()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                using var wrapper = CoreTestBase.CreateWrapper_NTFS_File_Existing();

                DeleteAndRecreate_AccessibleFile_1(NtfsFileSystemWrapperX.Construct(() => wrapper));
            }
        }

        [TestMethod("[VV][P] Delete on existing file & re-create")]
        public void DeleteAndRecreate_AccessibleFile_VV()
        {
            using var wrapper = WW.VV.Wrappers.VV.Factory.CreateWrapper_VV_Writeable_ABC_1();

            DeleteAndRecreate_AccessibleFile_1(wrapper);
        }

        [TestMethod("[NTFS][P] Delete on existing file & re-create (2)")]
        public void DeleteAndRecreate_AccessibleFile_1_NTFS()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                using var wrapper = CoreTestBase.CreateWrapper_NTFS_File_Existing();

                DeleteAndRecreate_AccessibleFile_2(NtfsFileSystemWrapperX.Construct(() => wrapper));
            }
        }

        [TestMethod("[VV][P] Delete on existing file & re-create (2)")]
        public void DeleteAndRecreate_AccessibleFile_1_VV()
        {
            using var wrapper = WW.VV.Wrappers.VV.Factory.CreateWrapper_VV_Writeable_ABC_1();

            DeleteAndRecreate_AccessibleFile_2(wrapper);
        }

        [TestMethod("[NTFS][P] Delete on existing file & re-create (3)")]
        public void DeleteAndRecreate_AccessibleFile_2_NTFS()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                using var wrapper = CoreTestBase.CreateWrapper_NTFS_File_Existing();

                DeleteAndRecreate_AccessibleFile_3(NtfsFileSystemWrapperX.Construct(() => wrapper));
            }
        }

        [TestMethod("[VV][P] Delete on existing file & re-create (3)")]
        public void DeleteAndRecreate_AccessibleFile_2_VV()
        {
            using var wrapper = WW.VV.Wrappers.VV.Factory.CreateWrapper_VV_Writeable_ABC_1();

            DeleteAndRecreate_AccessibleFile_3(wrapper);
        }

        //[TestMethod("Placeholder")]
        //public void CreateAlways_WriteableFile_VV_1()
        //{
        //    Assert.IsTrue(false, "Placeholder!");
        //}

        [TestCase(Label = "Delete on existing file & re-create")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void DeleteAndRecreate_AccessibleFile_1(IFileSystemWrapper wrapper)
        {
            var deleteResult = wrapper.DeleteFile("/a/b/c", out ErrorCode errorCode);

            Assert.IsTrue(deleteResult == true);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.CreateNew, CreationOptions.Normal, out errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            bool attributesResult = wrapper.GetAttributes("/a/b/c", out FileAttributes attributes, out errorCode);

            Assert.IsTrue(attributesResult);
            Assert.IsTrue(errorCode == ErrorCode.Success);
            Assert.IsTrue((attributes == FileAttributes.Normal) || (attributes == FileAttributes.Archive));

            accessor.Dispose();
        }
        [TestCase(Label = "Delete on existing file & re-create (2)")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void DeleteAndRecreate_AccessibleFile_2(IFileSystemWrapper wrapper)
        {
            var deleteResult = wrapper.DeleteFile("/a/b/c", out ErrorCode errorCode);

            Assert.IsTrue(deleteResult == true);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.CreateAlways, CreationOptions.Normal, out errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            bool attributesResult = wrapper.GetAttributes("/a/b/c", out FileAttributes attributes, out errorCode);

            Assert.IsTrue(attributesResult);
            Assert.IsTrue(errorCode == ErrorCode.Success);
            Assert.IsTrue((attributes == FileAttributes.Normal) || (attributes == FileAttributes.Archive));

            accessor.Dispose();
        }
        [TestCase(Label = "Delete on existing file & re-create (3)")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void DeleteAndRecreate_AccessibleFile_3(IFileSystemWrapper wrapper)
        {
            var deleteResult = wrapper.DeleteFile("/a/b/c", out ErrorCode errorCode);

            Assert.IsTrue(deleteResult == true);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.OpenAlways, CreationOptions.Normal, out errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            bool attributesResult = wrapper.GetAttributes("/a/b/c", out FileAttributes attributes, out errorCode);

            Assert.IsTrue(attributesResult);
            Assert.IsTrue(errorCode == ErrorCode.Success);
            Assert.IsTrue((attributes == FileAttributes.Normal) || (attributes == FileAttributes.Archive));

            accessor.Dispose();
        }

        [TestCase(Label = "Delete on existing file & dir")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Delete_AccessibleFileAndDirectory(IFileSystemWrapper wrapper)
        {
            var deleteResult = wrapper.DeleteFile("/a/b/c", out ErrorCode errorCode);

            Assert.IsTrue(deleteResult == true);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            var dirHandle = wrapper.OpenDirectory("/a/b", out errorCode);

            Assert.IsNotNull(dirHandle);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            bool hasContent = dirHandle.EnumerateObjects(out errorCode)?.Any(x => x.Name != "." && x.Name != "..") ?? false;

            Assert.IsTrue(errorCode == ErrorCode.Success);

            dirHandle.Dispose();

            if (hasContent == false)
            {
                deleteResult = wrapper.DeleteDirectory("/a/b", out errorCode);

                Assert.IsTrue(deleteResult == true);
                Assert.IsTrue(errorCode == ErrorCode.Success);
            }
        }

        [TestCase(Label = "Create new file and delete it via creation flag")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CreateAndDeleteOnClose(IFileSystemWrapper wrapper)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                {
                    var accessor = wrapper.CreateFile("/a", DesiredAccess.GenericRead | DesiredAccess.Delete, DesiredShare.Any, CreationDisposition.CreateNew, CreationOptions.Normal | CreationOptions.DeleteOnClose, out ErrorCode errorCode);

                    Assert.IsNotNull(accessor);
                    Assert.IsTrue(errorCode == ErrorCode.Success);

                    accessor.Dispose();

                    var accessor2 = wrapper.CreateFile("/a", DesiredAccess.GenericRead | DesiredAccess.Delete, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal | CreationOptions.DeleteOnClose, out errorCode);

                    Assert.IsNull(accessor2);
                    Assert.IsTrue(errorCode == ErrorCode.FileNotFound);
                }

                {
                    var accessor = wrapper.CreateFile("/b", DesiredAccess.GenericRead | DesiredAccess.Delete, DesiredShare.Any, CreationDisposition.CreateNew, CreationOptions.Normal | CreationOptions.DeleteOnClose, out ErrorCode errorCode);

                    Assert.IsNotNull(accessor);
                    Assert.IsTrue(errorCode == ErrorCode.Success);

                    accessor.ConfigureNoCleanup();
                    accessor.Dispose();

                    var accessor2 = wrapper.CreateFile("/b", DesiredAccess.GenericRead | DesiredAccess.Delete, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal | CreationOptions.DeleteOnClose, out errorCode);

                    Assert.IsNull(accessor2);
                    Assert.IsTrue(errorCode == ErrorCode.FileNotFound);
                }
            }
        }
    }
}