using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Wrappers.Common;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;

namespace WW.VV.Core.Tests.Objects
{
    [TestClass()]
    public partial class OpenExisting : TestCaseBase
    {
        [TestCase(Label = "OpenExisting on existing file")]
        [SetupRequirement(SetupRequirements.File_ABC)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void OpenExisting_File1(IFileSystemWrapper wrapper)
        {
            var accessor = wrapper.CreateFile("/a/b/c", DesiredAccess.Delete, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

            Assert.IsNotNull(accessor);
            Assert.IsTrue(result == ErrorCode.Success);

            accessor.Dispose();
        }
    }
}