namespace WW.VV.Tests.Generated.Windows.NTFS.Native.Core.Tests.Objects.ID
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class CheckFileIDAfterRestart: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("NTFS Check ID remains the same after volume restart")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/Native/Core/Tests/Objects/ID/CheckFileIDAfterRestart/Core_Tests_Objects_Delete_CreateWrapper_NTFS_File_ExistingReadOnly")]
		public void Core_Tests_Objects_Delete_CreateWrapper_NTFS_File_ExistingReadOnly()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.ID.CheckFileIDAfterRestart, () => new global::WW.VV.Wrappers.NTFS.NtfsFileSystemWrapperX(global::WW.VV.Core.Tests.Objects.Delete.CreateWrapper_NTFS_File_ExistingReadOnly()));
			}
		}
	}
}
