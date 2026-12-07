using Microsoft.VisualStudio.TestTools.UnitTesting;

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
public class Shelves: TestCaseBase
{
#warning TODO Move this to proper project
    private static Adapters.Common.IVirtualVolume GetShelveVolumeForLogicalStream()
    {
        string contentServerRoot = $"{WW.VV.Layers.PerforceMirror.Tests.Constants.TestContentRoot}\\Cs\\Root1";
        string shelveServerRoot = $"{WW.VV.Layers.PerforceMirror.Tests.Constants.TestContentRoot}\\Cs\\Shelves";

        TestCaseBase.PrepareDirectory(contentServerRoot);

        IObjectNameProvider objectNameProvider = ObjectNameProviderFactory.GetObjectNameProvider();

        WW.VV.Content.Perforce.ContentServer.Standard.Server contentServer = new(contentServerRoot, TestCaseBase.Logger, objectNameProvider, new(TestCaseBase.Logger), new Content.Perforce.ContentServer.Settings());
        WW.VV.Content.Perforce.ContentServer.IContentSource source;

        StreamDescriptor descriptor = new Api.P4StreamDescriptorBuilder()
            .WithStreamPath("//test/stream")
            .WithStreamName("stream")
            .WithPath(StreamPathEntryType.Share, "...", null)
//            .WithIgnore(StreamIgnoredEntryType.Default, "Templates/....ini")
            .Build();

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
           .WithTestPluginAdapter()
           .WithObjectNameProvider(objectNameProvider)
           .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
           .WithEmptyLocalLayer()
           .WithServerInformationSource(Constants.LocalP4Server, Constants.LocalP4User)
           .WithPerforceShelveLayerFromStream("cfg1", null, descriptor, 20, tmpStoreRoot: shelveServerRoot, readOnly: true)
           .WithPerforceMirrorLayerFromStream("cfg1", null, descriptor, 20, readOnly: true)
           .WithTestCaseMountRoot()
           .WithTestCaseStorageRoot()
           .WithTestCaseLogger() as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
           .BuildVolume();
    }

    private static Adapters.Common.IVirtualVolume GetShelveVolumeForVirtualStreamByName()
    {
        string contentServerRoot = $"{WW.VV.Layers.PerforceMirror.Tests.Constants.TestContentRoot}\\Cs\\Root1";
        string shelveServerRoot = $"{WW.VV.Layers.PerforceMirror.Tests.Constants.TestContentRoot}\\Cs\\Shelves";

        TestCaseBase.PrepareDirectory(contentServerRoot);

        IObjectNameProvider objectNameProvider = ObjectNameProviderFactory.GetObjectNameProvider();

        WW.VV.Content.Perforce.ContentServer.Standard.Server contentServer = new(contentServerRoot, TestCaseBase.Logger, objectNameProvider, new(TestCaseBase.Logger), new Content.Perforce.ContentServer.Settings());
        WW.VV.Content.Perforce.ContentServer.IContentSource source;
        IDirectoryCache directoryCache = new DirectoryCache(Path.Combine(contentServerRoot, "cache"), TestCaseBase.Logger);

        StreamDescriptor descriptor = new Api.P4StreamDescriptorBuilder()
            .WithStreamPath("//test/stream_virtual")
            .WithStreamName("stream_virtual")
            .WithStreamType(StreamType.Virtual)
            .WithPath(StreamPathEntryType.Share, "...", null)
            .WithParentStream("//test/stream")
            .Build();

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
           .WithTestPluginAdapter()
           .WithObjectNameProvider(objectNameProvider)
           .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
           .WithEmptyLocalLayer()
           .WithPerforceShelveLayerFromStream("cfg1-shelve", null, "//test/stream", 15, tmpStoreRoot: shelveServerRoot, readOnly: true)
           .WithPerforceMirrorLayerFromStream("cfg1-mirror", null, descriptor, 15, readOnly: true)
           .WithServerInformationSource(Constants.LocalP4Server, Constants.LocalP4User)
           .WithTestCaseMountRoot()
           .WithTestCaseStorageRoot()
           .WithTestCaseLogger() as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
           .UseDirectoryCache(directoryCache)
           .BuildVolume();
    }

    [TestMethod]
    public void VirtualStream_CheckContent()
    {
        using var innerWrapper = GetShelveVolumeForLogicalStream();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        {
            Assert.IsTrue(wrapper.GetAttributes("/large.txt", out FileAttributes attributes, out ErrorCode result) == true);
            Assert.IsTrue(result == ErrorCode.Success);
        }

        {
            Assert.IsTrue(wrapper.GetAttributes("/.gitattributes", out FileAttributes attributes, out ErrorCode result) == false);
            Assert.IsTrue(result == ErrorCode.FileNotFound);
        }

        {
            Assert.IsTrue(wrapper.GetAttributes("/README.md", out FileAttributes attributes, out ErrorCode result) == true);
            Assert.IsTrue(result == ErrorCode.Success);

            IHandle? handle = wrapper.CreateFile("/README.md", DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsNotNull(handle);

            byte[] buffer = new byte[4096];

            handle.Read(buffer, (uint) buffer.Length, out uint bytesRead, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(bytesRead > 0);

            string value = Encoding.Default.GetString(buffer);

            Assert.IsTrue(value.StartsWith("Hello World!"));
        }
    }

    [TestMethod]
    public void VirtualStream_CheckContent2()
    {
        using var innerWrapper = GetShelveVolumeForVirtualStreamByName();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        {
            Assert.IsTrue(wrapper.GetAttributes("/a/b/f", out FileAttributes attributes, out ErrorCode result) == true);
            Assert.IsTrue(result == ErrorCode.Success);
        }

        {
            Assert.IsTrue(wrapper.GetAttributes("/g", out FileAttributes attributes, out ErrorCode result) == false);
            Assert.IsTrue(result == ErrorCode.FileNotFound);
        }

        {
            Assert.IsTrue(wrapper.GetAttributes("/a/d", out FileAttributes attributes, out ErrorCode result) == true);
            Assert.IsTrue(result == ErrorCode.Success);

            IHandle? handle = wrapper.CreateFile("/a/d", DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsNotNull(handle);

            byte[] buffer = new byte[4096];

            handle.Read(buffer, (uint)buffer.Length, out uint bytesRead, out result);

            Assert.IsTrue(result == ErrorCode.Success);
            Assert.IsTrue(bytesRead > 0);

            string value = Encoding.Default.GetString(buffer);

            Assert.IsTrue(value.StartsWith("Lorem ipsum"));
        }

        {
            IHandle? handle = wrapper.OpenDirectory("/a", out ErrorCode result);

            Assert.IsNotNull(handle);
            Assert.IsTrue(result == ErrorCode.Success);

            IEnumerable<IObjectEnumInfo>? infos = handle.EnumerateObjects(out result);

            Assert.IsNotNull(infos);
            Assert.IsTrue(result == ErrorCode.Success);
        }
    }

    private static Adapters.Common.IVirtualVolume GetShelveVolumeForDepotPath(Server contentServer, IObjectNameProvider objectNameProvider)
    {
        string shelveServerRoot = $"{WW.VV.Layers.PerforceMirror.Tests.Constants.TestContentRoot}\\Cs\\Shelves";
        
        WW.VV.Content.Perforce.ContentServer.IContentSource source;
        string contentServerRoot = $"{WW.VV.Layers.PerforceMirror.Tests.Constants.TestContentRoot}\\Cs\\Root1";
        IDirectoryCache directoryCache = new DirectoryCache(Path.Combine(contentServerRoot, "cache"), TestCaseBase.Logger);

        StreamDescriptor descriptor = new Api.P4StreamDescriptorBuilder()
            .WithStreamPath("//test/stream")
            .WithStreamName("stream")
            .WithPath(StreamPathEntryType.Share, "...", null)
            .WithIgnore(StreamIgnoredEntryType.Default, "Templates/....ini")
            .Build();

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
           .WithTestPluginAdapter()
           .WithObjectNameProvider(objectNameProvider)
           .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
           .WithEmptyLocalLayer()
           .WithPerforceShelveLayerFromStream("cfg1", null, descriptor, 20, tmpStoreRoot: shelveServerRoot, readOnly: true)
           .WithTestCaseMountRoot()
           .WithTestCaseStorageRoot()
           .WithTestCaseLogger()
           .WithServerInformationSource(Constants.LocalP4Server, Constants.LocalP4User) as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
           .UseDirectoryCache(directoryCache)
           .BuildVolume();
    }

    private static Server ConstructContentServer(IObjectNameProvider objectNameProvider)
    {
        string contentServerRoot = $"{WW.VV.Layers.PerforceMirror.Tests.Constants.TestContentRoot}\\Cs\\Root1";

        TestCaseBase.PrepareDirectory(contentServerRoot);

        return new(contentServerRoot, TestCaseBase.Logger, objectNameProvider, new(TestCaseBase.Logger), new Content.Perforce.ContentServer.Settings());
    }

    [TestMethod]
    public void DepotPath_CheckAttributes1()
    {
        IObjectNameProvider objectNameProvider = ObjectNameProviderFactory.GetObjectNameProvider();

        using Server contentServer = ConstructContentServer(objectNameProvider);
        using var innerWrapper = GetShelveVolumeForDepotPath(contentServer, objectNameProvider);
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        Assert.IsTrue(wrapper.GetAttributes("/a/b/f", out FileAttributes attributes, out ErrorCode result) == true);
        Assert.IsTrue(result == ErrorCode.Success);
    }

    [TestMethod]
    public void DepotPath_CheckDeletedFile()
    {
        IObjectNameProvider objectNameProvider = ObjectNameProviderFactory.GetObjectNameProvider();

        using Server contentServer = ConstructContentServer(objectNameProvider);
        using var innerWrapper = GetShelveVolumeForDepotPath(contentServer, objectNameProvider);
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        Assert.IsTrue(wrapper.GetAttributes("/binary.exe", out FileAttributes attributes, out ErrorCode result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);
    }

    [TestMethod]
    public void DepotPath_CheckFileContent()
    {
        IObjectNameProvider objectNameProvider = ObjectNameProviderFactory.GetObjectNameProvider();

        using Server contentServer = ConstructContentServer(objectNameProvider);
        using var innerWrapper = GetShelveVolumeForDepotPath(contentServer, objectNameProvider);
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        IHandle? handle = wrapper.CreateFile("/hello!", DesiredAccess.ReadData, DesiredShare.Read, CreationDisposition.OpenExisting, CreationOptions.Normal, out ErrorCode result);

        Assert.IsTrue(result == ErrorCode.Success);
        Assert.IsNotNull(handle);

        byte[] buffer = new byte[4096];

        handle.Read(buffer, (uint)buffer.Length, out uint bytesRead, out result);

        Assert.IsTrue(result == ErrorCode.Success);
        Assert.IsTrue(bytesRead > 0);

        string value = Encoding.Default.GetString(buffer);

        Assert.IsTrue(value.StartsWith("hello!"));
    }

    [TestMethod]
    public void DepotPath_CheckFileContentX2()
    {
        DepotPath_CheckFileContent();
        DepotPath_CheckFileContent();
    }
}