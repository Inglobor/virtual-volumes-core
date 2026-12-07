namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Tests.Integration.Default.LargeWrite
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class WriteVeryLargeFile: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Writes large file into the workspace")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Tests/Integration/Default/LargeWrite/WriteVeryLargeFile/Wrappers_NTFS_Factory_CreateMinimalWrapper")]
		public void Wrappers_NTFS_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Tests.Integration.Default.LargeWrite.WriteVeryLargeFile, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Wrappers.NTFS.Factory.CreateMinimalWrapper()));
			}
		}
	}
}
