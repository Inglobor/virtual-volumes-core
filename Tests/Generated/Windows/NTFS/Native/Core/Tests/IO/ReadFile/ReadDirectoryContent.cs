namespace WW.VV.Tests.Generated.Windows.NTFS.Native.Core.Tests.IO.ReadFile
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class ReadDirectoryContent: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Read directory")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/Native/Core/Tests/IO/ReadFile/ReadDirectoryContent/Core_Tests_IO_ReadFile_ConstructNtfsWrapper")]
		public void Core_Tests_IO_ReadFile_ConstructNtfsWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.IO.ReadFile.ReadDirectoryContent, () => new global::WW.VV.Wrappers.NTFS.NtfsFileSystemWrapperX(global::WW.VV.Core.Tests.IO.ReadFile.ConstructNtfsWrapper()));
			}
		}
	}
}
