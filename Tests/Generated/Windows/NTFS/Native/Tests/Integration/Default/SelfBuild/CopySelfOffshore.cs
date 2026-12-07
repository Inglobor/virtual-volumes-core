namespace WW.VV.Tests.Generated.Windows.NTFS.Native.Tests.Integration.Default.SelfBuild
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class CopySelfOffshore: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Copy VV code to temp space")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/Native/Tests/Integration/Default/SelfBuild/CopySelfOffshore/Wrappers_NTFS_Factory_CreateMinimalWrapper")]
		public void Wrappers_NTFS_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Tests.Integration.Default.SelfBuild.CopySelfOffshore, () => new global::WW.VV.Wrappers.NTFS.NtfsFileSystemWrapperX(global::WW.VV.Wrappers.NTFS.Factory.CreateMinimalWrapper()));
			}
		}
	}
}
