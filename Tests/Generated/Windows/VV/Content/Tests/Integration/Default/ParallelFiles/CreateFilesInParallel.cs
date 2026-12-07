namespace WW.VV.Tests.Generated.Windows.VV.Tests.Integration.Default.ParallelFiles
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class CreateFilesInParallel: WW.VV.Tests.Common.TestCaseBase
	{
		[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[VV] Create large number of files in directory structure in parallel")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/VV/Content/Tests/Integration/Default/ParallelFiles/CreateFilesInParallel/Wrappers_VV_Factory_CreateMinimalWrapper")]
		public void Wrappers_VV_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Tests.Integration.Default.ParallelFiles.CreateFilesInParallel, global::WW.VV.Wrappers.VV.Factory.CreateMinimalWrapper);
			}
		}
	}
}
