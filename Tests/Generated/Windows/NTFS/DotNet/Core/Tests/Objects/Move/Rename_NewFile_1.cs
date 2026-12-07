namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.Objects.Move
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class Rename_NewFile_1: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Move new file")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/Objects/Move/Rename_NewFile_1/Wrappers_NTFS_Factory_CreateMinimalWrapper")]
		public void Wrappers_NTFS_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.Move.Rename_NewFile_1, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Wrappers.NTFS.Factory.CreateMinimalWrapper()));
			}
		}
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Move new file")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/Objects/Move/Rename_NewFile_1/Core_Tests_Objects_CoreTestBase_CreateWrapper_NTFS_File_Existing")]
		public void Core_Tests_Objects_CoreTestBase_CreateWrapper_NTFS_File_Existing()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.Move.Rename_NewFile_1, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.Objects.CoreTestBase.CreateWrapper_NTFS_File_Existing()));
			}
		}
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("NTFS Move new file")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/Objects/Move/Rename_NewFile_1/Core_Tests_Objects_Delete_CreateWrapper_NTFS_File_ExistingReadOnly")]
		public void Core_Tests_Objects_Delete_CreateWrapper_NTFS_File_ExistingReadOnly()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.Move.Rename_NewFile_1, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.Objects.Delete.CreateWrapper_NTFS_File_ExistingReadOnly()));
			}
		}
	}
}
