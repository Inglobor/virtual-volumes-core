namespace WW.VV.Tests.Generated.Windows.NTFS.Native.Core.Tests.Objects.ID
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class CheckFileIDAfterCreateAlways: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Check ID differs after re-creating file")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/Native/Core/Tests/Objects/ID/CheckFileIDAfterCreateAlways/Core_Tests_Objects_CoreTestBase_CreateWrapper_NTFS_File_Existing")]
		public void Core_Tests_Objects_CoreTestBase_CreateWrapper_NTFS_File_Existing()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.ID.CheckFileIDAfterCreateAlways, () => new global::WW.VV.Wrappers.NTFS.NtfsFileSystemWrapperX(global::WW.VV.Core.Tests.Objects.CoreTestBase.CreateWrapper_NTFS_File_Existing()));
			}
		}
	}
}
