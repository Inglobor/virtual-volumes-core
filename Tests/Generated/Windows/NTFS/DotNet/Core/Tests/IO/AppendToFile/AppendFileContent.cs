namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.IO.AppendToFile
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class AppendFileContent: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Append file content")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/IO/AppendToFile/AppendFileContent/Core_Tests_IO_AppendToFile_ConstructWinApiAdapter")]
		public void Core_Tests_IO_AppendToFile_ConstructWinApiAdapter()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.IO.AppendToFile.AppendFileContent, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.IO.AppendToFile.ConstructWinApiAdapter()));
			}
		}
	}
}
