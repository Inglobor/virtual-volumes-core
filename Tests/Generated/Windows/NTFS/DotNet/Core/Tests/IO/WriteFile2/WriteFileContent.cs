namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.IO.WriteFile2
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class WriteFileContent: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Writes with interleaving undefined segments on existing file, using 'OpenExisting' disposition")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/IO/WriteFile2/WriteFileContent/Core_Tests_IO_WriteFile2_ConstructNtfsWrapper")]
		public void Core_Tests_IO_WriteFile2_ConstructNtfsWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.IO.WriteFile2.WriteFileContent, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.IO.WriteFile2.ConstructNtfsWrapper()));
			}
		}
	}
}
