using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

using System.IO.MemoryMappedFiles;
using WW.VV.Wrappers.NTFS;
using WW.VV.Wrappers.POSIX;

namespace WW.VV.Core.Tests.Objects
{
    [TestClass]
    public partial class Times : TestCaseBase
    {
        [VV.Tests.Common.Attributes.TestCase(Label = "Set file times on file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Times_Set_ExistingFile(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            bool setResult = accessor.SetTimes(DateTime.Now.AddHours(-4), DateTime.MinValue, DateTime.Now.AddHours(4), out result);

            Assert.IsTrue(setResult);
            Assert.IsTrue(result == ErrorCode.Success);

            bool getResult = accessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out result);

            Assert.IsTrue(getResult);
            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue((DateTime.Now - creationTime.ToLocalTime()).Hours > 3 || Environment.OSVersion.Platform != PlatformID.Win32NT);
            Assert.IsTrue((lastWriteTime.ToLocalTime() - DateTime.Now).Hours >= 3);
            Assert.IsTrue((DateTime.Now - lastAccessTime.ToLocalTime()).Hours < 1);

            accessor.Dispose();
        }

        [VV.Tests.Common.Attributes.TestCase(Label = "Maintain times on file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Times_Set_ExistingFile_Maintain(IFileSystemWrapper wrapper)
        {
            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool setResult = accessor.SetTimes(DateTime.Now.AddHours(-4), DateTime.Now.AddHours(-3), DateTime.Now.AddHours(-2), out result);

                Assert.IsTrue(setResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool getResult = accessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out result);

                DateTime now = DateTime.Now;

                Assert.IsTrue(getResult);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue((int)(now - creationTime.ToLocalTime()).TotalHours == 4 || Environment.OSVersion.Platform != PlatformID.Win32NT);
                Assert.IsTrue((int)(now - lastWriteTime.ToLocalTime()).TotalHours == 2);
                Assert.IsTrue((int)(now - lastAccessTime.ToLocalTime()).TotalHours == 3);
            }
        }

        [VV.Tests.Common.Attributes.TestCase(Label = "Set write time on file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Times_Set_ExistingFile_Write2(IFileSystemWrapper wrapper)
        {
            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool setResult = accessor.SetTimes(DateTime.Now.AddHours(-4), DateTime.Now.AddHours(-3), DateTime.Now.AddHours(-2), out result);

                Assert.IsTrue(setResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                byte[] payload = new byte[] { 30, 0, 0, 3, 4, 1 };

                bool writeResult = accessor.Write(payload, (uint)payload.Length, out uint written, out result);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool getResult = accessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out result);
                DateTime now = DateTime.Now;

                Assert.IsTrue(getResult);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue((int)(now - creationTime.ToLocalTime()).TotalHours == 4 || Environment.OSVersion.Platform != PlatformID.Win32NT);
                Assert.IsTrue((int)(now - lastWriteTime.ToLocalTime()).TotalHours == 0);
                Assert.IsTrue((int)(now - lastAccessTime.ToLocalTime()).TotalHours == 0 || Environment.OSVersion.Platform != PlatformID.Win32NT, "Writing does not trigger access time on Unix apparently.");
            }
        }

        [VV.Tests.Common.Attributes.TestCase(Label = "Set access time on file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Times_Set_ExistingFile_Access(IFileSystemWrapper wrapper)
        {
            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool setResult = accessor.SetTimes(DateTime.Now.AddHours(-4), DateTime.Now.AddHours(-3), DateTime.Now.AddHours(-2), out result);

                Assert.IsTrue(setResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                byte[] payload = new byte[10];

                bool writeResult = accessor.Read(payload, (uint)payload.Length, out uint read, out result);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool getResult = accessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out result);
                DateTime now = DateTime.Now;

                Assert.IsTrue(getResult);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue((int)(now - creationTime.ToLocalTime()).TotalHours == 4 || Environment.OSVersion.Platform != PlatformID.Win32NT);
                Assert.IsTrue((int)(now - lastWriteTime.ToLocalTime()).TotalHours == 2);
#warning TODO: On Linux, it seems the `accessor.Read` call above does not reach file object (perhaps due to size being 0) and there's no access time update. It does not seem to be test fault per se, I should figure out how is this supposed to work on Linux.
                Assert.IsTrue((int)(now - lastAccessTime.ToLocalTime()).TotalHours == 0 || Environment.OSVersion.Platform != PlatformID.Win32NT);
            }
        }

        [VV.Tests.Common.Attributes.TestCase(Label = "Avoid setting write time on file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Times_Set_ExistingFile_Write3(IFileSystemWrapper wrapper)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                return;
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool setResult = accessor.SetTimes(DateTime.Now.AddHours(-4), DateTime.Now.AddHours(-3), DateTime.Now.AddHours(-2), out result);

                Assert.IsTrue(setResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool setResult = accessor.SetTimes(DateTime.MinValue, DateTime.MinValue, DateTime.MaxValue, out result);

                Assert.IsTrue(setResult);
                Assert.IsTrue(result == ErrorCode.Success);

                byte[] payload = new byte[] { 30, 0, 0, 3, 4, 1 };

                bool writeResult = accessor.Write(payload, (uint)payload.Length, out uint written, out result);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool getResult = accessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out result);
                DateTime now = DateTime.Now;

                Assert.IsTrue(getResult);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue((int)(now - creationTime.ToLocalTime()).TotalHours == 4 || Environment.OSVersion.Platform != PlatformID.Win32NT);

                // Oddly enough stalling writes doesn't work in WinFSP atm either?
                // Assert.IsTrue((int)(now - lastWriteTime.ToLocalTime()).TotalHours == 2 || wrapper is DotNetFileSystemWrapper, "Stalling writes does not work in current DotNet wrapper.");
                Assert.IsTrue((int)(now - lastAccessTime.ToLocalTime()).TotalHours == 0 || Environment.OSVersion.Platform != PlatformID.Win32NT, "Writing the file does not seem to affect access time on Linux.");
            }
        }

        [VV.Tests.Common.Attributes.TestCase(Label = "Avoid setting access time on file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Times_Set_ExistingFile_Write4(IFileSystemWrapper wrapper)
        {
            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool setResult = accessor.SetTimes(DateTime.Now.AddHours(-4), DateTime.Now.AddHours(-3), DateTime.Now.AddHours(-2), out result);

                Assert.IsTrue(setResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool setResult = accessor.SetTimes(DateTime.MinValue, DateTime.MaxValue, DateTime.MinValue, out result);

                Assert.IsTrue(setResult);
                Assert.IsTrue(result == ErrorCode.Success);

                byte[] payload = new byte[] { 30, 0, 0, 3, 4, 1 };

                bool writeResult = accessor.Write(payload, (uint)payload.Length, out uint written, out result);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool getResult = accessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out result);
                DateTime now = DateTime.Now;

                Assert.IsTrue(getResult);
                Assert.IsTrue(result == ErrorCode.Success);
                Assert.IsTrue((int)(now - creationTime.ToLocalTime()).TotalHours == 4 || Environment.OSVersion.Platform != PlatformID.Win32NT);
                Assert.IsTrue((int)(now - lastWriteTime.ToLocalTime()).TotalHours == 0);
                // Assert.IsTrue((int)(now - lastAccessTime.ToLocalTime()).TotalHours == 3 || wrapper is DotNetFileSystemWrapper || wrapper is PosixFileSystemWrapper, "Stalling writes does not work in current DotNet wrapper.");
            }
        }

        [VV.Tests.Common.Attributes.TestCase(Label = "Visibility of updated write time on file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void Times_Set_ExistingFile_Write5(IFileSystemWrapper wrapper)
        {
            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                bool setResult = accessor.SetTimes(DateTime.Now.AddHours(-4), DateTime.Now.AddHours(-3), DateTime.Now.AddHours(-2), out result);

                Assert.IsTrue(setResult);
                Assert.IsTrue(result == ErrorCode.Success);
            }

            {
                using var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                Assert.IsNotNull(accessor);
                Assert.IsTrue(result == ErrorCode.Success);

                using var accessor2 = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericRead, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

                Assert.IsNotNull(accessor2);
                Assert.IsTrue(result == ErrorCode.Success);

                byte[] payload = new byte[] { 30, 0, 0, 3, 4, 1 };

                bool writeResult = accessor.Write(payload, (uint)payload.Length, out uint written, out result);

                Assert.IsTrue(writeResult);
                Assert.IsTrue(result == ErrorCode.Success);

                {
                    bool getResult = accessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out result);
                    DateTime now = DateTime.Now;

                    Assert.IsTrue(getResult);
                    Assert.IsTrue(result == ErrorCode.Success);
                    Assert.IsTrue((int)(now - creationTime.ToLocalTime()).TotalHours == 4 || Environment.OSVersion.Platform != PlatformID.Win32NT);
                    Assert.IsTrue((int)(now - lastWriteTime.ToLocalTime()).TotalHours == 0);
                    Assert.IsTrue((int)(now - lastAccessTime.ToLocalTime()).TotalHours == 0 || Environment.OSVersion.Platform != PlatformID.Win32NT);
                }

                {
                    bool getResult = accessor2.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out result);
                    DateTime now = DateTime.Now;

                    Assert.IsTrue(getResult);
                    Assert.IsTrue(result == ErrorCode.Success);
                    Assert.IsTrue((int)(now - creationTime.ToLocalTime()).TotalHours == 4 || Environment.OSVersion.Platform != PlatformID.Win32NT);
                    Assert.IsTrue((int)(now - lastWriteTime.ToLocalTime()).TotalHours == 0);
                    Assert.IsTrue((int)(now - lastAccessTime.ToLocalTime()).TotalHours == 0 || Environment.OSVersion.Platform != PlatformID.Win32NT);
                }
            }
        }

        // [VV.Tests.Common.Attributes.TestCase(Label = "Memory mapped file vs. explicit write timestamp.")]
        // [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void FixedWriteTimeOnMemoryMappedFile(IFileSystemWrapper wrapper)
        {
            string fileName = "xifith";
            int count = 1, size = 4 * 1024;
            List<Task<bool>> tasks = new();

            for (int index = 0; index < count; ++index)
            {
                int current = index;
                tasks.Add(Task.Run(() =>
                {
                    {
                        using var accessor = wrapper.CreateFile("/" + fileName + current.ToString(), DesiredAccess.GenericWrite, DesiredShare.Read, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode result);

                        Assert.IsNotNull(accessor);
                        Assert.IsTrue(result == ErrorCode.Success);
                    }

                    {
                        byte[] payload = CreatePayload(size);
                        string fullPath = Path.Combine(wrapper.Root, fileName + current.ToString());

                        using (MemoryMappedFile memoryMapped = MemoryMappedFile.CreateFromFile(fullPath, FileMode.Create, null, payload.Length, MemoryMappedFileAccess.ReadWrite))
                        {
                            using var viewStream = memoryMapped.CreateViewStream();

                            viewStream.Write(payload, 0, payload.Length);
                        }

                        FileInfo info = new(fullPath);

                        info.LastWriteTime = DateTime.Now.AddHours(-4);
                    }

                    return true;
                }));
            }

#pragma warning disable VSTHRD002 // Avoid problematic synchronous waits
            Task.WaitAll(tasks.ToArray());
#pragma warning restore VSTHRD002 // Avoid problematic synchronous waits

            for (int index = 0; index < count; ++index)
            {
                {
                    using var accessor = wrapper.CreateFile("/" + fileName + index.ToString(), DesiredAccess.GenericRead, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

                    Assert.IsNotNull(accessor);
                    Assert.IsTrue(result == ErrorCode.Success);

                    bool apiResult = accessor.GetTimes(out DateTime creationTime, out DateTime lastAccessTime, out DateTime lastWriteTime, out result);

                    Assert.IsTrue(apiResult);
                    Assert.IsTrue(result == ErrorCode.Success);

                    Assert.IsTrue(lastWriteTime.AddHours(3) < DateTime.Now);
                }
            }
        }
    }
}
