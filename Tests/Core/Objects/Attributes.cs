using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.VV;
using WW.VV.Api.Tests.Factories;
using WW.VV.Api.InProc;

namespace WW.VV.Core.Tests.Objects
{
    [TestClass]
    public partial class Attributes : TestCaseBase
    {
        [TestCase(Label = "Get attributes on existing file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        public static void Attributes_Get_NormalFile(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.ReadAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool retVal = accessor.GetAttributes(out var attributes, out result);

            Assert.IsTrue(retVal);
            Assert.IsTrue(result == ErrorCode.Success);
            //Assert.IsTrue(attributes == FileAttributes.Normal);
            Assert.IsTrue((attributes == FileAttributes.Archive) || (attributes == FileAttributes.Normal) || (attributes == 0));

            accessor.Dispose();
        }

        [TestCase(Label = "Get attributes on existing read-only file")]
        [SetupRequirement(SetupRequirements.File_ABC_Readonly)]
        public static void Attributes_Get_ReadOnlyFile(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.ReadAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool retVal = accessor.GetAttributes(out var attributes, out result);

            Assert.IsTrue(retVal);
            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(attributes == FileAttributes.ReadOnly);

            accessor.Dispose();
        }

        [TestCase(Label = "Get attributes on existing writeable file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        public static void Attributes_Get_StdFile(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.ReadAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool retVal = accessor.GetAttributes(out var attributes, out result);

            Assert.IsTrue(retVal);
            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue((attributes == FileAttributes.Archive) || (attributes == FileAttributes.Normal) || (attributes == 0));

            accessor.Dispose();
        }
        [TestCase(Label = "Set attributes on existing writeable file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Attributes_Set_RO_StdFile(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool retVal0 = accessor.SetAttributes(FileAttributes.ReadOnly, out result);

            Assert.IsTrue(retVal0);
            Assert.IsTrue(result == ErrorCode.Success);

            bool retVal = accessor.GetAttributes(out var attributes, out result);

            Assert.IsTrue(retVal);
            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(attributes.HasFlag(FileAttributes.ReadOnly));

            accessor.Dispose();
        }
        [TestCase(Label = "Set attributes on existing static file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.NonWriteableWorkspace)]
        public static void Attributes_VV_Set_StaticLayerOnly(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.ReadAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool retVal0 = accessor.SetAttributes(FileAttributes.ReadOnly, out result);

            Assert.IsTrue(retVal0 == false);
            Assert.IsTrue(result == ErrorCode.AccessDenied);

            accessor.Dispose();
        }

        [TestCase(Label = "Set attributes on non-existing static file")]
        [SetupRequirement(SetupRequirements.Object_ACD, Inverse = true)]
        public static void Attributes_Set_RO_NoFile(IFileSystemWrapper wrapper)
        {
            bool result0 = wrapper.SetAttributes("/a/c/d", FileAttributes.ReadOnly, out ErrorCode result);

            Assert.IsTrue(result0 == false);
            Assert.IsTrue(result == ErrorCode.PathNotFound);
        }

        [TestSetup(ContentPlatform = ContentSource.VV)]
        [SetupProvision(SetupRequirements.File_ABC)]
        [SetupProvision(SetupRequirements.WriteableWorkspace)]
        public static VvApiContentAdapter CreateWrapper_VV_WriteAndStaticLayer_ABC()
        {
            var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
               .WithEmptyLocalLayer()
               .WithStaticLayer("cfg1", "/a/b", new VV.Layers.Static.DirConfigurationBuilder()
                    .WithSelf("", 1)
                    .WithIncrementalFile("c", 2, 10)
                    .WithDir(new VV.Layers.Static.DirConfigurationBuilder()
                        .WithSelf("places", 3)
                        .WithIncrementalFile("Ost Guruth", 4, 5)
                        .WithIncrementalFile("Osgiliath", 5, 50)
                        .Construct())
                    .Construct())
               .WithTestCaseLogger()
               .WithTestCaseStorageRoot() as IInProcVolumeBuilder;

            return builder
               .BuildInternalContentAdapter();
        }
        [TestCase(Label = "Get attributes on existing directory")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        public static void Attributes_Get_Dir(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a", DesiredAccess.ReadAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool retVal = accessor.GetAttributes(out var attributes, out result);

            Assert.IsTrue(retVal);
            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(attributes.HasFlag(FileAttributes.Directory), "FSO has to have `Directory` flag; it can have other flags as well (Linux R/W rights).");

            accessor.Dispose();
        }
        [TestCase(Label = "Get attributes on existing directory from static layer")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.NonWriteableWorkspace)]
        public static void Attributes_Get_StaticDir(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a", DesiredAccess.ReadAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool retVal = accessor.GetAttributes(out var attributes, out result);

            Assert.IsTrue(retVal);
            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue((attributes & FileAttributes.Directory) == FileAttributes.Directory);

            accessor.Dispose();
        }

        [TestCase(Label = "Unset RO attribute on existing RO file and ensure neighbour file object still exists")]
        [SetupRequirement(SetupRequirements.File_ABC_Readonly)]
        [SetupRequirement(SetupRequirements.File_ABD)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Attributes_UnsetROAndCheckOtherFile(IFileSystemWrapper wrapper)
        {
            // Ensure the file exists and is visible
            {
                var accessor = wrapper.CreateFile("/a/b/d", DesiredAccess.ReadAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                DesiredAccess access = (Environment.OSVersion.Platform == PlatformID.Win32NT || wrapper.SetAttributesRequiresWrite) ? DesiredAccess.WriteAttributes : DesiredAccess.ReadAttributes;
                var accessor = wrapper.CreateFile("/a/b/c", access, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool retVal = accessor.GetAttributes(out var attributes, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue(attributes.HasFlag(FileAttributes.ReadOnly));

                bool retVal0 = accessor.SetAttributes(FileAttributes.Normal, out result);

                Assert.IsTrue(retVal0);
                Assert.IsTrue(result == ErrorCode.Success);

                retVal = accessor.GetAttributes(out attributes, out result);

                Assert.IsTrue(retVal);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsFalse(attributes.HasFlag(FileAttributes.ReadOnly));

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/a/b", DesiredAccess.ReadAttributes, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.BackupSemantics, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                var objects = accessor.EnumerateObjects(out result);

                Assert.IsTrue(result == ErrorCode.Success);

                Assert.IsNotNull(objects);
                Assert.IsTrue(objects.Count() > 1);


                accessor.Dispose();
            }
        }
    }
}