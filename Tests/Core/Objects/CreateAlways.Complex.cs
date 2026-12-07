using Microsoft.VisualStudio.TestTools.UnitTesting;
using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.NTFS;

namespace WW.VV.Core.Tests.Objects
{
    public partial class CreateAlways: TestCaseBase
    {
        [TestCase()]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.NonWriteableWorkspace)]
        public static void VolumeTest_StaticLayer_Dispositions_File_ExistingImpl_1_1(IFileSystemWrapper wrapper)
        {
            VolumeTest_StaticLayer_Dispositions_File_ExistingImpl_1(wrapper);
        }

        [TestCase()]
        [SetupRequirement(SetupRequirements.File_ABC_Readonly)]
        public static void VolumeTest_StaticLayer_Dispositions_File_ExistingImpl_1(IFileSystemWrapper wrapper)
        {
            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.None, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.AlreadyExists);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateNew, CreationOptions.Normal, out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.FileExists);
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.AccessDenied || (wrapper is DotNetFileSystemWrapper), "DotNet wrapper forces write access internally when doing CreateAlways");
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.InvalidParameter || (result == ErrorCode.AccessDenied));
                // Assert.IsTrue(result == ErrorCode.InvalidParameter || (Environment.OSVersion.Platform != PlatformID.Win32NT));
                // Assert.IsTrue(result == ErrorCode.AccessDenied || (Environment.OSVersion.Platform != PlatformID.Unix));
            }
        }

        [TestCase(Label = "Attempt CreateAlways with insufficient access rights on writeable content")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void VolumeTest_StaticLayer_Dispositions_File_ExistingImpl_2(IFileSystemWrapper wrapper)
        {
            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.None, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.AlreadyExists);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateNew, CreationOptions.Normal, out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.FileExists);
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.AlreadyExists);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out ErrorCode result);

                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    Assert.IsTrue(accessor == null);
                    Assert.IsTrue(result == ErrorCode.InvalidParameter);
                }
                else
                {
                    // Unix access rights don't mind "read access and truncation" as long as user can write to that file
                    if (accessor != null)
                    {
                        Assert.IsTrue(result == ErrorCode.Success);
                    
                        accessor.Dispose();
                    }
                    else
                    {
                        Assert.IsTrue(result == ErrorCode.InvalidParameter);
                    }
                }
            }
        }

        [TestCase()]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        public static void CreateNewFileInNewSubDirInNonEmptyRoot(IFileSystemWrapper wrapper)
        {
            {
                var accessor = wrapper.CreateDirectory("/b", out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }
        }
    }
}