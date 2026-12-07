namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.IO.ReadFile_2
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class ReadFileContent: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Read")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/IO/ReadFile_2/ReadFileContent/Core_Tests_IO_ReadFile_2_ConstructNtfsWrapper")]
		public void Core_Tests_IO_ReadFile_2_ConstructNtfsWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.IO.ReadFile_2.ReadFileContent, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.IO.ReadFile_2.ConstructNtfsWrapper()));
			}
		}
	}
}
