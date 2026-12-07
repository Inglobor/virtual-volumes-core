namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.IO.WriteFile
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class WriteFileContent: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("Base write test")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/IO/WriteFile/WriteFileContent/Core_Tests_IO_WriteFile_ConstructWinApiContentLayer")]
		public void Core_Tests_IO_WriteFile_ConstructWinApiContentLayer()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.IO.WriteFile.WriteFileContent, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.IO.WriteFile.ConstructWinApiContentLayer()));
			}
		}
	}
}
