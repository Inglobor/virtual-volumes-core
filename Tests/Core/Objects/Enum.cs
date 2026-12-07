using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests.Objects
{
    [TestClass]
    public partial class Enum : TestCaseBase
    {
        [TestCase(Label = "Get attributes on existing file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        public static void Enum_Get_NormalDir(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            IObjectEnumInfo? objectInfo = accessor.EnumerateObject("b", out result);

            Assert.IsNotNull(objectInfo);
            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(objectInfo.Name == "b");
            Assert.IsTrue((objectInfo.Attributes & (uint)FileAttributes.Directory) != 0);
            Assert.IsTrue(objectInfo.CreationTime != DateTime.MinValue);
            Assert.IsTrue(objectInfo.LastAccessTime != DateTime.MinValue);
            Assert.IsTrue(objectInfo.LastWriteTime != DateTime.MinValue);
            Assert.IsTrue(objectInfo.Size == 0);

            accessor.Dispose();
        }

        [TestCase(Label = "Get attributes on existing file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        public static void Enum_FullContent(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            IEnumerable<IObjectEnumInfo>? objectInfos = accessor.EnumerateObjects(out result);

            Assert.IsNotNull(objectInfos);
            Assert.IsTrue(result == ErrorCode.Success);
            //Assert.IsTrue(objectInfos.Count() > 0);

            var objectInfo = objectInfos?.FirstOrDefault(e => e.Name == "b");

            Assert.IsNotNull(objectInfo);
            Assert.IsTrue(objectInfo.Name == "b");
            Assert.IsTrue((objectInfo.Attributes & (uint)FileAttributes.Directory) != 0);
            Assert.IsTrue(objectInfo.CreationTime != DateTime.MinValue);
            Assert.IsTrue(objectInfo.LastAccessTime != DateTime.MinValue);
            Assert.IsTrue(objectInfo.LastWriteTime != DateTime.MinValue);
            Assert.IsTrue(objectInfo.Size == 0);

            // TODO: Check '.' and '..' as well!!

            accessor.Dispose();
        }

        [TestCase(Label = "Enumerate deleted file")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Enum_DeletedContent(IFileSystemWrapper wrapper)
        {
            {
                using var accessor1 = wrapper.CreateDirectory("/a0", out ErrorCode errorCode1);

                Assert.IsNotNull(accessor1);
                Assert.IsTrue(errorCode1 == ErrorCode.Success);
            }

            using var dirAccessor = wrapper.CreateFile("/a0", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(dirAccessor);
            Assert.IsTrue(result == ErrorCode.Success);

            {
                using var fileAccessor = wrapper.CreateFile("/a0/a1", DesiredAccess.Delete, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result2);

                Assert.IsNotNull(fileAccessor);
                Assert.IsTrue(result2 == ErrorCode.Success);

                bool bres = fileAccessor.SetDeleteFlag(true, out result2);

                Assert.IsTrue(result2 == ErrorCode.Success);
                Assert.IsTrue(bres);
            }

            IEnumerable<IObjectEnumInfo>? objectInfos = dirAccessor.EnumerateObjects(out result);

            Assert.IsNotNull(objectInfos);
            Assert.IsTrue(result == ErrorCode.Success);
            //Assert.IsTrue(objectInfos.Count() > 0);

            var objectInfo = objectInfos?.FirstOrDefault(e => e.Name == "a1");

            Assert.IsNull(objectInfo);
        }

        [TestCase(Label = "Enumerate deleted file 2")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        public static void Enum_DeletedContent2(IFileSystemWrapper wrapper)
        {
            using var dirAccessor = wrapper.CreateFile("/a/b", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(dirAccessor);
            Assert.IsTrue(result == ErrorCode.Success);

            {
                using var fileAccessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite | DesiredAccess.Delete, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result2);

                Assert.IsNotNull(fileAccessor);
                Assert.IsTrue(result2 == ErrorCode.Success);

                bool bres = fileAccessor.SetDeleteFlag(true, out result2);

                Assert.IsTrue(result2 == ErrorCode.Success);
                Assert.IsTrue(bres);
            }

            IEnumerable<IObjectEnumInfo>? objectInfos = dirAccessor.EnumerateObjects(out result);

            Assert.IsNotNull(objectInfos);
            Assert.IsTrue(result == ErrorCode.Success);

            var objectInfo = objectInfos?.FirstOrDefault(e => e.Name == "c");

            Assert.IsNull(objectInfo);
        }
    }
}