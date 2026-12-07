using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests
{
    public partial class VolumeTests
    {
        private static void VolumeTestImpl(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", Wrappers.Common.DesiredAccess.GenericRead, Wrappers.Common.DesiredShare.Read, Wrappers.Common.CreationDisposition.OpenExisting, Wrappers.Common.CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            var accessor2 = wrapper.CreateFile("/a/b/c1", Wrappers.Common.DesiredAccess.GenericRead, Wrappers.Common.DesiredShare.Read, Wrappers.Common.CreationDisposition.OpenExisting, Wrappers.Common.CreationOptions.Normal, out result);

            Assert.IsTrue(accessor2 == null);
            Assert.IsTrue(result == Wrappers.Common.ErrorCode.FileNotFound);

            var accessor3 = wrapper.CreateFile("/a/b/d/e", Wrappers.Common.DesiredAccess.GenericRead, Wrappers.Common.DesiredShare.Read, Wrappers.Common.CreationDisposition.OpenExisting, Wrappers.Common.CreationOptions.Normal, out result);

            Assert.IsTrue(accessor3 == null);
            Assert.IsTrue(result == Wrappers.Common.ErrorCode.PathNotFound);

            accessor.Dispose();
        }

        private static void VolumeTest_StaticLayer_HandleCollisions_FileImpl(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.None, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsNotNull(accessor);

            var accessor2 = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

            Assert.IsTrue(accessor2 == null);
            Assert.IsTrue(result == ErrorCode.SharingViolation);

            accessor.Dispose();

            var accessor3 = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

            Assert.IsNotNull(accessor3);
            Assert.IsTrue(result == ErrorCode.Success);

            accessor3.Dispose();
        }

        private static void VolumeTest_LocalLayer_GeneralIOImpl(IFileSystemWrapper wrapper)
        {
            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.None, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.PathNotFound);
            }

            {
                var accessor = wrapper.CreateDirectory("/a", out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.OpenDirectory("/a/b", out ErrorCode result);

                Assert.IsNull(accessor);
                Assert.IsTrue(result == ErrorCode.FileNotFound);
            }

            {
                var accessor = wrapper.CreateDirectory("/a/b", out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.CreateNew, CreationOptions.Normal, out ErrorCode result);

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

                // "GenericWrite" absent
                Assert.IsTrue(accessor == null, "CreateFile with TruncateExisting disposition requires GenericWrite priviledge.");
                Assert.IsTrue(result == ErrorCode.InvalidParameter);
            }

            {
                var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/a/b/d", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out ErrorCode result);

                // "GenericWrite" absent
                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.InvalidParameter);
            }

            {
                var accessor = wrapper.CreateFile("/a/b/d", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.FileNotFound);
            }

            {
                var accessor = wrapper.CreateFile("/a/b/d/e", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.TruncateExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.PathNotFound);
            }

            {
                var accessor = wrapper.OpenDirectory("/a/b/d", out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.FileNotFound);
            }

            {
                var accessor = wrapper.OpenDirectory("/a/b/d/e", out ErrorCode result);

                Assert.IsTrue(accessor == null);
                Assert.IsTrue(result == ErrorCode.PathNotFound);
            }

            {
                var accessor = wrapper.CreateFile("/a/b/f", DesiredAccess.GenericWrite, DesiredShare.Read | DesiredShare.Write, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/a/b/f", DesiredAccess.GenericWrite, DesiredShare.Read | DesiredShare.Write, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.AlreadyExists);

                var accessor2 = wrapper.CreateFile("/a/b/f", DesiredAccess.GenericWrite, DesiredShare.Read | DesiredShare.Write, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

                Assert.IsNotNull(accessor2);
                Assert.IsTrue(result == ErrorCode.Success);

                var accessor3 = wrapper.CreateFile("/a/b/f", DesiredAccess.GenericWrite, DesiredShare.None, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

                Assert.IsTrue(accessor3 == null, "Handle failure expected: share mode is not compatible with existing handles");
                Assert.IsTrue(result == ErrorCode.SharingViolation);

                accessor.Dispose();
                accessor2.Dispose();
            }

            // TODO: Provide simplified case for ^ as well
        }

        [TestCase(Label = "General file IO")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void VolumeTest_LocalLayer_File_IOImpl(IFileSystemWrapper wrapper)
        {
            {
                var accessor = wrapper.CreateFile("/a", DesiredAccess.GenericRead, DesiredShare.Read | DesiredShare.Write, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                var accessor = wrapper.CreateFile("/a", DesiredAccess.GenericRead, DesiredShare.Read | DesiredShare.Write, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);
                byte[] payload = CreatePayload(1024);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool writeResult = accessor.Write(payload, (uint) payload.Length, out uint bytesWritten, out result);

                Assert.IsTrue(writeResult == false, "Write fails due to absent write access");
                Assert.IsTrue(bytesWritten == 0);
                Assert.IsTrue(result == ErrorCode.AccessDenied || Environment.OSVersion.Platform != PlatformID.Win32NT);
                Assert.IsTrue(result == ErrorCode.InvalidHandle || result == ErrorCode.AccessDenied || Environment.OSVersion.Platform != PlatformID.Unix);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/b", DesiredAccess.GenericWrite, DesiredShare.Read | DesiredShare.Write, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);
                byte[] payload = CreatePayload(1024);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool writeResult = accessor.Write(payload, (uint)payload.Length, out uint bytesWritten, out result);

                Assert.IsTrue(writeResult == true);
                Assert.IsTrue(bytesWritten == payload.Length);
                Assert.IsTrue(result == ErrorCode.Success);

                byte[] reverseReadBuffer = new byte[payload.Length];
                bool readResult = accessor.Read(reverseReadBuffer, (uint)reverseReadBuffer.Length, out uint bytesRead, out result);

                Assert.IsTrue(readResult == false, "Read fails due to absent read access");
                Assert.IsTrue(bytesRead == 0);
                Assert.IsTrue(result == ErrorCode.AccessDenied || Environment.OSVersion.Platform != PlatformID.Win32NT);
                Assert.IsTrue(result == ErrorCode.InvalidHandle || result == ErrorCode.AccessDenied || Environment.OSVersion.Platform != PlatformID.Unix);

                accessor.Dispose();
            }

            {
                var accessor = wrapper.CreateFile("/c", DesiredAccess.GenericWrite | DesiredAccess.ReadData, DesiredShare.Read | DesiredShare.Write, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);
                byte[] payload = CreatePayload(1024);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool writeResult = accessor.Write(payload, (uint)payload.Length, out uint bytesWritten, out result);

                Assert.IsTrue(writeResult == true);
                Assert.IsTrue(bytesWritten == payload.Length);
                Assert.IsTrue(result == ErrorCode.Success);

                bool seekResult = accessor.Seek(0, MoveMethod.FILE_BEGIN, out result);

                Assert.IsTrue(seekResult == true);
                Assert.IsTrue(result == ErrorCode.Success);

                byte[] reverseReadBuffer = new byte[payload.Length];
                bool readResult = accessor.Read(reverseReadBuffer, (uint)reverseReadBuffer.Length, out uint bytesRead, out result);

                Assert.IsTrue(readResult == true);
                Assert.IsTrue(bytesWritten == bytesRead);
                Assert.IsTrue(result == ErrorCode.Success);

                Assert.IsTrue(ByteArrayCompare(payload, reverseReadBuffer) == true);

                accessor.Dispose();
            }
        }
    }
}