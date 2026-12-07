namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.VolumeTests
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class VolumeTest_LocalLayer_File_IOImpl: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] General file IO")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/VolumeTests/VolumeTest_LocalLayer_File_IOImpl/Wrappers_NTFS_Factory_CreateMinimalWrapper")]
		public void Wrappers_NTFS_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.VolumeTests.VolumeTest_LocalLayer_File_IOImpl, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Wrappers.NTFS.Factory.CreateMinimalWrapper()));
			}
		}
	}
}
