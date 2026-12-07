namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Core.Tests.Objects.Attributes
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class Attributes_Get_ReadOnlyFile: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("NTFS Get attributes on existing read-only file")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Core/Tests/Objects/Attributes/Attributes_Get_ReadOnlyFile/Core_Tests_Objects_Delete_CreateWrapper_NTFS_File_ExistingReadOnly")]
		public void Core_Tests_Objects_Delete_CreateWrapper_NTFS_File_ExistingReadOnly()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::WW.VV.Core.Tests.Objects.Attributes.Attributes_Get_ReadOnlyFile, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Core.Tests.Objects.Delete.CreateWrapper_NTFS_File_ExistingReadOnly()));
			}
		}
	}
}
