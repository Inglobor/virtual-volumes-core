using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Reflection.Metadata;
using System.Text;

using WW.VV.Api.Factories;
using WW.VV.Api.InProc;
using WW.VV.Api.Tests.Factories;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.Common;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Standard;
using WW.VV.Core;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.Common;
using WW.VV.Wrappers.NTFS;
using WW.VV.Wrappers.VV;

namespace WW.VV.Layers.PerforceMirror.Tests;

[TestClass]
public class Streams: TestCaseBase
{
    // [TestMethod]
    //public void VirtualStream_Ntfs()
    //{
    //    using NtfsFileSystemWrapper wrapper = new(@"c:\code\ww\ue_ops_test\", true, false);

    //    DoStreamTestOnWrapper(wrapper);
    //}

    public void VirtualStream()
    {
        using var innerWrapper = GetVolumeForServerVirtualStream();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        DoStreamTestOnWrapper(wrapper);
    }

    [TestMethod]
    public void VirtualStream_CheckIgnoredFileInSubFolder()
    {
        using var innerWrapper = GetVolumeForServerVirtualStream();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        CheckIgnoredFileInSubFolder(wrapper);
    }

    [TestMethod]
    public void VirtualStream_CheckIgnoredFileInIgnoreRoot()
    {
        using var innerWrapper = GetVolumeForServerVirtualStream();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        CheckIgnoredFileInIgnoreRoot(wrapper);
    }

    [TestMethod]
    public void VirtualStream_CheckExcludedFolder()
    {
        using var innerWrapper = GetVolumeForServerVirtualStream();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        CheckExcludedFolder(wrapper);
    }

    [TestMethod]
    public void VirtualStream_CheckOriginalRemappedFolderDoesNotExist()
    {
        using var innerWrapper = GetVolumeForServerVirtualStream();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        CheckOriginalRemappedFolderDoesNotExist(wrapper);
    }

    [TestMethod]
    public void VirtualStream_CheckRemappedFolder()
    {
        using var innerWrapper = GetVolumeForServerVirtualStream();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        CheckRemappedFolder(wrapper);
    }

    [TestMethod]
    public void VirtualStream_CheckRegularFolder()
    {
        using var innerWrapper = GetVolumeForServerVirtualStream();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        CheckRegularFolder(wrapper);
    }

    private void DoStreamTestOnWrapper(IFileSystemWrapper wrapper)
    {
        CheckRegularFolder(wrapper);
        CheckRemappedFolder(wrapper);
        CheckOriginalRemappedFolderDoesNotExist(wrapper);
    }

	[Obsolete]
    private static void CheckIgnoredFileInSubFolder(IFileSystemWrapper wrapper)
    {
        Assert.IsTrue(wrapper.GetAttributes("/Templates/Template1/Config/Dummy/Dummy.ini", out FileAttributes attributes, out ErrorCode result) == false);
        Assert.IsTrue(result == ErrorCode.PathNotFound);
    }

	[Obsolete]
    private static void CheckIgnoredFileInIgnoreRoot(IFileSystemWrapper wrapper)
    {
        Assert.IsTrue(wrapper.GetAttributes("/Templates/Dummy.ini", out FileAttributes attributes, out ErrorCode result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);
    }

	[Obsolete]
    private static void CheckExistingFileAmongIgnores(IFileSystemWrapper wrapper)
    {
        Assert.IsTrue(wrapper.GetAttributes("/Templates/Template1/manifest.json", out FileAttributes attributes, out ErrorCode result));
        Assert.IsTrue(attributes.HasFlag(FileAttributes.Directory) == false);
        Assert.IsTrue(result == ErrorCode.Success);
    }

	[Obsolete]
    private static void CheckExcludedFolder(IFileSystemWrapper wrapper)
    {
        Assert.IsTrue(wrapper.GetAttributes("/Features", out FileAttributes attributes, out ErrorCode result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);
    }

    private static void CheckOriginalRemappedFolderDoesNotExist(IFileSystemWrapper wrapper)
    {
        Assert.IsTrue(wrapper.GetAttributes("/Samples", out FileAttributes attributes, out ErrorCode result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);
    }

    private static void CheckRemappedFolder(IFileSystemWrapper wrapper)
    {
        Assert.IsTrue(wrapper.GetAttributes("/Examples", out FileAttributes attributes, out ErrorCode result));
        Assert.IsTrue(attributes.HasFlag(FileAttributes.Directory));
        Assert.IsTrue(result == ErrorCode.Success);
    }

    private static void CheckRegularFolder(IFileSystemWrapper wrapper)
    {
        Assert.IsTrue(wrapper.GetAttributes("/Engine", out FileAttributes attributes, out ErrorCode result));
        Assert.IsTrue(attributes.HasFlag(FileAttributes.Directory));
        Assert.IsTrue(result == ErrorCode.Success);
    }

    private static Adapters.Common.IVirtualVolume GetVolumeForServerVirtualStream()
    {
        string contentServerRoot = $"{WW.VV.Layers.PerforceMirror.Tests.Constants.TestContentRoot}\\Cs\\Root1";

        TestCaseBase.PrepareDirectory(contentServerRoot);

        IObjectNameProvider objectNameProvider = ObjectNameProviderFactory.GetObjectNameProvider();

        WW.VV.Content.Perforce.ContentServer.Standard.Server contentServer = new(contentServerRoot, TestCaseBase.Logger, objectNameProvider, new(TestCaseBase.Logger), new Content.Perforce.ContentServer.Settings());
        WW.VV.Content.Perforce.ContentServer.IContentSource source;

        IDirectoryCache directoryCache = new DirectoryCache(Path.Combine(contentServerRoot, "cache"), TestCaseBase.Logger);

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
           .WithTestPluginAdapter()
           .WithObjectNameProvider(objectNameProvider)
           .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
           .WithEmptyLocalLayer()
           .WithPerforceMirrorLayerFromStream("cfg1", null, "//ue/ops_test", 100, readOnly: true)
           .WithTestCaseMountRoot()
           .WithTestCaseStorageRoot()
           .WithTestCaseLogger()
           .WithServerInformationSource(Constants.LocalP4Server, Constants.LocalP4User) as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
           .UseDirectoryCache(directoryCache)
           .BuildVolume();
    }
}