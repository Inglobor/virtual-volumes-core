namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.Objects.Dispositions
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class VolumeTest_StaticLayer_Dispositions_File_ExistingImpl_2: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Attempt CreateAlways with insufficient access rights on writeable content")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/Objects/Dispositions/VolumeTest_StaticLayer_Dispositions_File_ExistingImpl_2/Core_Tests_Objects_CoreTestBase_CreateWrapper_NTFS_File_Existing")]
		public void Core_Tests_Objects_CoreTestBase_CreateWrapper_NTFS_File_Existing()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.Dispositions.VolumeTest_StaticLayer_Dispositions_File_ExistingImpl_2, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.Objects.CoreTestBase.CreateWrapper_NTFS_File_Existing()));
			}
		}
	}
}
