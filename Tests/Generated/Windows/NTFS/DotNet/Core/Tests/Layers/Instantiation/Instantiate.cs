namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.Layers.Instantiation
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class Instantiate: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Instantiate a file")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/Layers/Instantiation/Instantiate/Core_Tests_Layers_Instantiation_ConstructWinApiLayer")]
		public void Core_Tests_Layers_Instantiation_ConstructWinApiLayer()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Layers.Instantiation.Instantiate, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.Layers.Instantiation.ConstructWinApiLayer()));
			}
		}
	}
}
