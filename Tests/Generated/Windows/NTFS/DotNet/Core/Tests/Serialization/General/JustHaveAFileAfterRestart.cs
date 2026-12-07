namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.Serialization.General
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class JustHaveAFileAfterRestart: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Base serialization test")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/Serialization/General/JustHaveAFileAfterRestart/Wrappers_NTFS_Factory_CreateMinimalWrapper")]
		public void Wrappers_NTFS_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Serialization.General.JustHaveAFileAfterRestart, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Wrappers.NTFS.Factory.CreateMinimalWrapper()));
			}
		}
	}
}
