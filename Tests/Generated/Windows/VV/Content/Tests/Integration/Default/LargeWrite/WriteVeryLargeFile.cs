namespace WW.VV.Tests.Generated.Windows.VV.Tests.Integration.Default.LargeWrite
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class WriteVeryLargeFile: WW.VV.Tests.Common.TestCaseBase
	{
		[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[VV] Writes large file into the workspace")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/VV/Content/Tests/Integration/Default/LargeWrite/WriteVeryLargeFile/Wrappers_VV_Factory_CreateMinimalWrapper")]
		public void Wrappers_VV_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Tests.Integration.Default.LargeWrite.WriteVeryLargeFile, global::WW.VV.Wrappers.VV.Factory.CreateMinimalWrapper);
			}
		}
	}
}
