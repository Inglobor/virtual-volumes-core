namespace WW.VV.Tests.Generated.Windows.NTFS.DotNet.Default.HelloWorld
{
	[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
	public class CreateAndBuildSampleApplication2: WW.VV.Tests.Common.TestCaseBase
	{
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
		[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod("[NTFS] Create, build, restart filesystem, and run dotnet 'HelloWorld' application")]
		[WW.VV.Tests.Common.Attributes.Generated(LogicalPath="/Windows/NTFS/DotNet/Default/HelloWorld/CreateAndBuildSampleApplication2/Wrappers_NTFS_Factory_CreateMinimalWrapper")]
		public void Wrappers_NTFS_Factory_CreateMinimalWrapper()
		{
			using (new global::WW.VV.Tests.Common.TestMonitoringScope())
			{
				RunTest(global::Default.HelloWorld.CreateAndBuildSampleApplication2, () => new global::WW.VV.Wrappers.NTFS.DotNetFileSystemWrapper(global::WW.VV.Wrappers.NTFS.Factory.CreateMinimalWrapper()));
			}
		}
	}
}
