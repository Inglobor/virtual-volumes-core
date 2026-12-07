namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.Objects.CreateAlways
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class CreateAlways_NewFile: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] CreateAlways on non-existent file in writeable layer")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/Objects/CreateAlways/CreateAlways_NewFile/Core_Tests_Objects_CoreTestBase_CreateWrapper_NTFS_File_Existing")]
		public void Core_Tests_Objects_CoreTestBase_CreateWrapper_NTFS_File_Existing()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.CreateAlways.CreateAlways_NewFile, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.Objects.CoreTestBase.CreateWrapper_NTFS_File_Existing()));
			}
		}
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("NTFS CreateAlways on non-existent file in writeable layer")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/Objects/CreateAlways/CreateAlways_NewFile/Core_Tests_Objects_Delete_CreateWrapper_NTFS_File_ExistingReadOnly")]
		public void Core_Tests_Objects_Delete_CreateWrapper_NTFS_File_ExistingReadOnly()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.CreateAlways.CreateAlways_NewFile, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.Objects.Delete.CreateWrapper_NTFS_File_ExistingReadOnly()));
			}
		}
	}
}
