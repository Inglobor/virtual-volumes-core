using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;

using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests.IO
{
    /// <summary>
    /// Test case working with generic content to be read.
    /// </summary>
    [TestClass]
    public class ReadFile_4: TestCaseBase
    {
        [TestCase(Label = $"Read test content ({nameof(SetupRequirements.TestContent1)})")]
        [SetupRequirement(SetupRequirements.File_ABC_TestContent1)]
        public static void ReadFile(IFileSystemWrapper fileSystem)
        {
            // Construct test content
            byte[] readBuffer = new byte[SetupRequirements.TestContent1.Length];
            var handle = fileSystem.CreateFile("/a/b/c", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode error);

            Assert.IsTrue(error == ErrorCode.Success);
            Assert.IsNotNull(handle);

            bool readResult = handle.Read(readBuffer, (uint)readBuffer.Length, out uint bytesRead, out error);

            Assert.IsTrue(readResult);
            Assert.AreEqual(bytesRead, (uint) readBuffer.Length);
            Assert.IsTrue(error == ErrorCode.Success);
            Assert.IsTrue(ByteArrayMatch(SetupRequirements.TestContent1.AsSpan(0, (int)bytesRead), readBuffer.AsSpan(0, (int)bytesRead)));

            handle.Dispose();
        }
    }
}
