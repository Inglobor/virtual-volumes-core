using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests.Objects
{
    [TestClass()]
    public partial class Move : CoreTestBase
    {
        [VV.Tests.Common.Attributes.TestCase(Label= "Move existing file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.Object_ABD, Inverse = true)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Rename_ExistingFile_1(IFileSystemWrapper wrapper)
        {
            var moveResult = wrapper.MoveFile("/a/b/c", "/a/b/d", false, out ErrorCode errorCode);

            Assert.IsTrue(moveResult == true);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            var accessor0 = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal, out errorCode);

            Assert.IsNull(accessor0);
            Assert.IsTrue(errorCode == ErrorCode.FileNotFound);

            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.CreateNew, CreationOptions.Normal, out errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            bool attributesResult = wrapper.GetAttributes("/a/b/d", out FileAttributes attributes, out errorCode);

            Assert.IsTrue(attributesResult);
            Assert.IsTrue(errorCode == ErrorCode.Success);
            Assert.IsTrue((attributes == FileAttributes.Normal) || (attributes == FileAttributes.Archive));

            accessor.Dispose();
        }

        [VV.Tests.Common.Attributes.TestCase(Label = "Move new file")]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Rename_NewFile_1(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/aaa", DesiredAccess.GenericWrite, DesiredShare.Any, CreationDisposition.CreateNew, CreationOptions.Normal, out ErrorCode errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            accessor.Dispose();

            var moveResult = wrapper.MoveFile("/aaa", "/aaa.tmp", false, out errorCode);

            Assert.IsTrue(moveResult == true);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            accessor = wrapper.CreateFile("/aaa", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal, out errorCode);

            Assert.IsNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.FileNotFound);

            accessor = wrapper.CreateFile("/aaa.tmp", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal, out errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            accessor.Dispose();
        }

        [VV.Tests.Common.Attributes.TestCase(Label = "Move existing file to existing file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.Object_ABD, Inverse = true)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Rename_ExistingFile_To_ExistingFile(IFileSystemWrapper wrapper)
        {
            var accessor0 = wrapper.CreateFile("/a/b/d", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode errorCode);

            Assert.IsNotNull(accessor0);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            accessor0.Dispose();

            var moveResult = wrapper.MoveFile("/a/b/c", "/a/b/d", true, out errorCode);

            Assert.IsTrue(moveResult == true);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            var accessor1 = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal, out errorCode);

            Assert.IsNull(accessor1);
            Assert.IsTrue(errorCode == ErrorCode.FileNotFound);

            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.CreateNew, CreationOptions.Normal, out errorCode);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(errorCode == ErrorCode.Success);

            bool attributesResult = wrapper.GetAttributes("/a/b/d", out FileAttributes attributes, out errorCode);

            Assert.IsTrue(attributesResult);
            Assert.IsTrue(errorCode == ErrorCode.Success);
            Assert.IsTrue((attributes == FileAttributes.Normal) || (attributes == FileAttributes.Archive));

            accessor.Dispose();
        }
    }
}