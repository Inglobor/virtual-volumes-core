namespace WW.VV.Tests.Generated.Windows.VV.Core.Tests.Serialization.General
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class JustHaveAFileAfterRestart: WW.VV.Tests.Common.TestCaseBase
	{
		[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[VV] Base serialization test")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/VV/Content/Core/Tests/Serialization/General/JustHaveAFileAfterRestart/Wrappers_VV_Factory_CreateMinimalWrapper")]
		public void Wrappers_VV_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Serialization.General.JustHaveAFileAfterRestart, global::WW.VV.Wrappers.VV.Factory.CreateMinimalWrapper);
			}
		}
	}
}
