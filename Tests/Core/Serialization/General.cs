using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests.Serialization
{
    [TestClass]
    public partial class General : TestCaseBase
    {
        [TestCase(Label = "Base serialization test")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        public static void JustHaveAFileAfterRestart(IFileSystemWrapper fileSystem)
        {
            var handle = fileSystem.CreateFile("/a", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode error);

            Assert.IsNotNull(handle);
            Assert.IsTrue(error == ErrorCode.Success);

            handle.Dispose();

            fileSystem.Restart();

            handle = fileSystem.CreateFile("/a", DesiredAccess.Read, DesiredShare.Read, CreationDisposition.OpenAlways, CreationOptions.Normal, out error);

            Assert.IsNotNull(handle);
            Assert.IsTrue(error == ErrorCode.AlreadyExists);

            handle.Dispose();
        }
    }
}