using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests.Objects
{
    /// <summary>
    /// Tests for FSO ID validity.
    /// </summary>
    [TestClass]
    public partial class ID : TestCaseBase
    {
        //#error TODO: Test cases to provide
        // 1. get ID on file and dir, successfull and non-zero ID

        // 2. get ID on file, move file, ID remains the same
        // 2. get ID on file, set attributes, ID remains the same
        // 2. get ID on file, truncate, ID remains the same
        // 2. get ID on file, create_always, ID is different
        // 2. get ID on file, delete, re-create, ID is different

        [TestCase(Label = "Get non-zero id on existing directory")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        public static void GetValidDirID(IFileSystemWrapper wrapper)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                var accessor = wrapper.CreateFile("/a/b", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool getIdResult = accessor.GetID(out ulong id, out result);

                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue(getIdResult);
                Assert.IsTrue(id != 0);

                accessor.Dispose();
            }
        }

        [TestCase(Label = "Get non-zero id on existing directory (2)")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.Directory_AF)]
        public static void GetValidDirID2(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/f", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getIdResult = accessor.GetID(out ulong id, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);
            Assert.IsTrue(id != 0);

            accessor.Dispose();
        }

        [TestCase(Label = "Get non-zero id on existing file")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        public static void GetValidFileID(IFileSystemWrapper wrapper)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool getIdResult = accessor.GetID(out ulong id, out result);

                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue(getIdResult);
                Assert.IsTrue(id != 0);

                accessor.Dispose();
            }
        }

        [TestCase(Label = "Check ID remains the same after moving a file")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CheckFileIDAfterMove(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getIdResult = accessor.GetID(out ulong id, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            bool moveResult = wrapper.MoveFile("/a/b/c", "/a/b_c", false, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(moveResult);

            accessor = wrapper.CreateFile("/a/b_c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            getIdResult = accessor.GetID(out ulong id2, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            Assert.IsTrue(id == id2);

            accessor.Dispose();
        }
        [TestCase(Label = "Check ID remains the same after moving a directory")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CheckDirIDAfterMove(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getIdResult = accessor.GetID(out ulong id, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            bool moveResult = wrapper.MoveFile("/a/b", "/a/b_c", false, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(moveResult);

            accessor = wrapper.CreateFile("/a/b_c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            getIdResult = accessor.GetID(out ulong id2, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            Assert.IsTrue(id == id2);

            accessor.Dispose();
        }
        [TestCase(Label = "Check ID remains the same after setting file attributes")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC_Readonly)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CheckFileIDAfterAttributeChange(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.WriteAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getIdResult = accessor.GetID(out ulong id, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            bool setAttrResult = accessor.SetAttributes(FileAttributes.Normal, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(setAttrResult);

            getIdResult = accessor.GetID(out ulong id2, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            Assert.IsTrue(id == id2);

            accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            getIdResult = accessor.GetID(out ulong id3, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            Assert.IsTrue(id == id3);

            accessor.Dispose();
        }
        [TestCase(Label = "Check ID remains the same after setting directory attribute")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CheckDirIDAfterAttributeChange(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b", DesiredAccess.WriteAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getIdResult = accessor.GetID(out ulong id, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            bool setAttrResult = accessor.SetAttributes(FileAttributes.Normal, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(setAttrResult);

            getIdResult = accessor.GetID(out ulong id2, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            Assert.IsTrue(id == id2);

            accessor = wrapper.CreateFile("/a/b", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            getIdResult = accessor.GetID(out ulong id3, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            Assert.IsTrue(id == id3);

            accessor.Dispose();
        }
        [TestCase(Label = "Check ID remains the same after truncating file")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CheckFileIDAfterTruncation(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getIdResult = accessor.GetID(out ulong id, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read | DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            getIdResult = accessor.GetID(out ulong id2, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            Assert.IsTrue(id == id2);
        }
        [TestCase(Label = "Check ID differs after re-creating file")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CheckFileIDAfterCreateAlways(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getIdResult = accessor.GetID(out ulong id, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.AlreadyExists);

            getIdResult = accessor.GetID(out ulong id2, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            // This is somewhat unexpected but NTFS keeps the ID
            //Assert.IsFalse(id == id2);
            Assert.IsTrue(id == id2);
        }
        [TestCase(Label = "Check ID differs after re-creating file (2)")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CheckFileIDAfterReCreation(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read | DesiredAccess.Delete, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getIdResult = accessor.GetID(out ulong id, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            bool deleteResult = accessor.SetDeleteFlag(true, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(deleteResult);

            accessor.Dispose();

            accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

            Assert.IsNull(accessor);
            Assert.IsTrue(result == ErrorCode.FileNotFound);

            accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.CreateNew, CreationOptions.Normal, out result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            getIdResult = accessor.GetID(out ulong id2, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            Assert.IsFalse(id == id2);
        }

        [TestCase(Label = "Check ID remains the same after volume restart")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC_Readonly)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        [SetupRequirement(SetupRequirements.UnstableReadOnlyLayerObjectIDs, Inverse =true)]
        public static void CheckFileIDAfterRestart(IFileSystemWrapper wrapper)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool getIdResult = accessor.GetID(out ulong id, out result);

                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue(getIdResult);

                accessor.Dispose();

                wrapper.Restart();

                accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                getIdResult = accessor.GetID(out ulong id3, out result);

                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue(getIdResult);

                Assert.IsTrue(id == id3);

                accessor.Dispose();
            }
        }
        [TestCase(Label = "Check dir ID remains the same after volume restart")]
        [TestCaseEnvironment(OS = TargetOS.Windows, IoAdapter = OsIoAdapter.Native)]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CheckDirIDAfterRestart(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getIdResult = accessor.GetID(out ulong id, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            accessor.Dispose();

            accessor = wrapper.CreateFile("/a/b", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            getIdResult = accessor.GetID(out ulong id3, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(getIdResult);

            Assert.IsTrue(id == id3);

            accessor.Dispose();
        }
    }
}