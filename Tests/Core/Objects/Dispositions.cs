using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests.Objects
{
    public class Dispositions: TestCaseBase
    {
      
        [TestCase(Label = "Attempt CreateAlways with insufficient access rights on writeable content")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void VolumeTest_StaticLayer_Dispositions_File_ExistingImpl_2(IFileSystemWrapper wrapper)
        {
            {
                var accessor = wrapper.CreateFile("/b", DesiredAccess.GenericRead, DesiredShare.None, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNull(accessor);
                Assert.IsTrue(result == ErrorCode.FileNotFound);
            }

            {
                var accessor = wrapper.CreateFile("/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateNew, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/d", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/e", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.FileNotFound);
            }

            {
                var accessor = wrapper.CreateDirectory("/e", out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/e/b", DesiredAccess.GenericRead, DesiredShare.None, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/e/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNull(accessor);
                Assert.IsTrue(result == ErrorCode.FileNotFound);
            }

            {
                var accessor = wrapper.CreateFile("/e/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateNew, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/e/d", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/e/e", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.FileNotFound);
            }
        }
    }
}