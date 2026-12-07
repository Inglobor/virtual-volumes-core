namespace WW.VV.Tests.Generated.Windows.VV.Core.Tests.Objects.Delete
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class CreateAndDeleteOnClose: WW.VV.Tests.Common.TestCaseBase
	{
		[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[VV] Create new file and delete it via creation flag")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/VV/Content/Core/Tests/Objects/Delete/CreateAndDeleteOnClose/Wrappers_VV_Factory_CreateMinimalWrapper")]
		public void Wrappers_VV_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.Delete.CreateAndDeleteOnClose, global::WW.VV.Wrappers.VV.Factory.CreateMinimalWrapper);
			}
		}
	}
}
