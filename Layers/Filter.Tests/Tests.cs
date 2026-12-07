using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Api.InProc;
using WW.VV.Api.Tests.Factories;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Tests.Common;
using WW.VV.Wrappers.Common;
using WW.VV.Wrappers.NTFS;

namespace WW.VV.Layers.Filter.Tests;

[TestClass]
public partial class Tests
{
    [TestMethod]
    public void TestExclude()
    {
        using var innerWrapper = ExcludeTestSetup();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        Assert.IsTrue(wrapper.GetAttributes("/a", out FileAttributes attributes, out ErrorCode result) == true);
        Assert.IsTrue(result == ErrorCode.Success);

        Assert.IsTrue(wrapper.GetAttributes("/a/b/c", out attributes, out result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);

        Assert.IsTrue(wrapper.GetAttributes("/b", out attributes, out result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);

        Assert.IsTrue(wrapper.GetAttributes("/b/d", out attributes, out result) == false);
        Assert.IsTrue(result == ErrorCode.PathNotFound);
    }

    [TestMethod]
    public void TestInclude()
    {
        using var innerWrapper = IncludeTestSetup1();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        Assert.IsTrue(wrapper.GetAttributes("/a/b/d", out FileAttributes attributes, out ErrorCode result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);

        Assert.IsTrue(wrapper.GetAttributes("/a", out attributes, out result) == true);
        Assert.IsTrue(result == ErrorCode.Success);

        Assert.IsTrue(wrapper.GetAttributes("/a/b/c", out attributes, out result) == true);
        Assert.IsTrue(result == ErrorCode.Success);

        Assert.IsTrue(wrapper.GetAttributes("/b", out attributes, out result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);

        Assert.IsTrue(wrapper.GetAttributes("/b/d", out attributes, out result) == false);
        Assert.IsTrue(result == ErrorCode.PathNotFound);
    }

    [TestMethod]
    public void TestInclude2()
    {
        using var innerWrapper = IncludeTestSetup2();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        Assert.IsTrue(wrapper.GetAttributes("/a", out FileAttributes attributes, out ErrorCode result) == true);
        Assert.IsTrue(result == ErrorCode.Success);

        Assert.IsTrue(wrapper.GetAttributes("/a/b/e", out attributes, out result) == true);
        Assert.IsTrue(result == ErrorCode.Success);

        Assert.IsTrue(wrapper.GetAttributes("/a/b/c", out attributes, out result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);

        Assert.IsTrue(wrapper.GetAttributes("/b", out attributes, out result) == false);
        Assert.IsTrue(result == ErrorCode.FileNotFound);

        Assert.IsTrue(wrapper.GetAttributes("/b/d", out attributes, out result) == false);
        Assert.IsTrue(result == ErrorCode.PathNotFound);
    }

    [TestMethod]
    public void TestEnum1()
    {
        using var innerWrapper = IncludeTestSetup2();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        {
            IHandle? handle = wrapper.OpenDirectory("/a", out ErrorCode result);

            Assert.IsNotNull(handle);
            Assert.IsTrue(result == ErrorCode.Success);

            var objects = handle.EnumerateObjects(out result);

            Assert.IsNotNull(objects);
            Assert.IsTrue(result == ErrorCode.Success);

            Assert.AreEqual(objects.Count(), 1);
            Assert.AreEqual(objects.First().Name, "b");
            Assert.IsTrue((objects.First().Attributes & (uint) FileAttributes.Directory) == (uint) FileAttributes.Directory);

            handle.Dispose();
        }

        {
            IHandle? handle = wrapper.OpenDirectory("/a/b", out ErrorCode result);

            Assert.IsNotNull(handle);
            Assert.IsTrue(result == ErrorCode.Success);

            var objects = handle.EnumerateObjects(out result);

            Assert.IsNotNull(objects);
            Assert.IsTrue(result == ErrorCode.Success);

            Assert.AreEqual(objects.Count(), 1);
            Assert.AreEqual(objects.First().Name, "e");
            Assert.IsTrue((objects.First().Attributes & (uint) FileAttributes.Directory) == (uint) FileAttributes.Directory);

            handle.Dispose();
        }

        {
            IHandle? handle = wrapper.OpenDirectory("/a/b/e", out ErrorCode result);

            Assert.IsNotNull(handle);
            Assert.IsTrue(result == ErrorCode.Success);

            var objects = handle.EnumerateObjects(out result);

            Assert.IsNotNull(objects);
            Assert.IsTrue(result == ErrorCode.Success);

            Assert.AreEqual(objects.Count(), 2);
            Assert.AreEqual(objects.First().Name, "c");
            Assert.IsTrue((objects.First().Attributes & (uint) FileAttributes.Directory) == 0);
            Assert.AreEqual(objects.Last().Name, "d");
            Assert.IsTrue((objects.Last().Attributes & (uint) FileAttributes.Directory) == 0);

            handle.Dispose();
        }
    }

    [TestMethod]
    public void TestEnum2()
    {
        using var innerWrapper = IncludeTestSetup3();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        {
            IHandle? handle = wrapper.OpenDirectory("", out ErrorCode result);

            Assert.IsNotNull(handle);
            Assert.IsTrue(result == ErrorCode.Success);

            var objects = handle.EnumerateObjects(out result);

            Assert.IsNotNull(objects);
            Assert.IsTrue(result == ErrorCode.Success);

            Assert.AreEqual(objects.Count(), 1);
            Assert.AreEqual(objects.First().Name, "b");
            Assert.IsTrue((objects.First().Attributes & (uint) FileAttributes.Directory) == (uint) FileAttributes.Directory);

            handle.Dispose();
        }

        {
            IHandle? handle = wrapper.OpenDirectory("/b", out ErrorCode result);

            Assert.IsNotNull(handle);
            Assert.IsTrue(result == ErrorCode.Success);

            var objects = handle.EnumerateObjects(out result);

            Assert.IsNotNull(objects);
            Assert.IsTrue(result == ErrorCode.Success);

            Assert.AreEqual(objects.Count(), 1);
            Assert.AreEqual(objects.First().Name, "d");
            Assert.IsTrue((objects.First().Attributes & (uint) FileAttributes.Directory) == 0);

            handle.Dispose();
        }
    }

    [TestMethod]
    public void TestEnum3()
    {
        using var innerWrapper = IncludeTestSetup4();
        using NtfsFileSystemWrapper wrapper = new(innerWrapper.MountPath, true, false);

        {
            IHandle? handle = wrapper.OpenDirectory("", out ErrorCode result);

            Assert.IsNotNull(handle);
            Assert.IsTrue(result == ErrorCode.Success);

            var objects = handle.EnumerateObjects(out result);

            Assert.IsNotNull(objects);
            Assert.IsTrue(result == ErrorCode.Success);

            Assert.AreEqual(objects.Count(), 1);
            Assert.AreEqual(objects.First().Name, "b");
            Assert.IsTrue((objects.First().Attributes & (uint) FileAttributes.Directory) == (uint) FileAttributes.Directory);

            handle.Dispose();
        }

        {
            IHandle? handle = wrapper.OpenDirectory("/b", out ErrorCode result);

            Assert.IsNotNull(handle);
            Assert.IsTrue(result == ErrorCode.Success);

            var objects = handle.EnumerateObjects(out result);

            Assert.IsNotNull(objects);
            Assert.IsTrue(result == ErrorCode.Success);

            Assert.AreEqual(objects.Count(), 0);

            handle.Dispose();
        }
    }

    public static Adapters.Common.IVirtualVolume IncludeTestSetup1()
    {
        DirectoryConfiguration filterDirConfiguration = new();

        filterDirConfiguration.Exclude("/a");
        filterDirConfiguration.Include("/a/b/c");
        // filterDirConfiguration.Include("/a/b/c");
        filterDirConfiguration.Exclude("/b");

        Static.DirectoryCfgNode staticDirConfiguration = GetStaticLayerDirConfiguration();

        var builder = InProcVolumeBuilder.CreateBuilder()
           .WithTestPluginAdapter()
           .WithEmptyLocalLayer()
           .WithFilterLayer("cfg0", filterDirConfiguration, null)
           .WithStaticLayer("cfg1", null, staticDirConfiguration)
           .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "VV") + TestCaseBase.GetTestSpecificPath())
           .WithTestCaseStorageRoot()
           .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder!.BuildVolume();
    }

    public static Adapters.Common.IVirtualVolume IncludeTestSetup2()
    {
        DirectoryConfiguration filterDirConfiguration = new();

        filterDirConfiguration.Exclude("/a");
        filterDirConfiguration.Include("/a/b/e");
        filterDirConfiguration.Exclude("/b");

        Static.DirectoryCfgNode staticDirConfiguration = GetStaticLayerDirConfiguration();

        var builder = InProcVolumeBuilder.CreateBuilder()
           .WithTestPluginAdapter()
           .WithEmptyLocalLayer()
           .WithFilterLayer("cfg0", filterDirConfiguration, null)
           .WithStaticLayer("cfg1", null, staticDirConfiguration)
           .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "VV") + TestCaseBase.GetTestSpecificPath())
           .WithTestCaseStorageRoot()
           .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder!.BuildVolume();
    }

    public static Adapters.Common.IVirtualVolume IncludeTestSetup3()
    {
        DirectoryConfiguration filterDirConfiguration = new();

        filterDirConfiguration.Exclude("/a");
        filterDirConfiguration.Include("");

        Static.DirectoryCfgNode staticDirConfiguration = GetStaticLayerDirConfiguration();

        var builder = InProcVolumeBuilder.CreateBuilder()
           .WithTestPluginAdapter()
           .WithEmptyLocalLayer()
           .WithFilterLayer("cfg0", filterDirConfiguration, null)
           .WithStaticLayer("cfg1", null, staticDirConfiguration)
           .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "VV") + TestCaseBase.GetTestSpecificPath())
           .WithTestCaseStorageRoot()
           .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder!.BuildVolume();
    }

    public static Adapters.Common.IVirtualVolume IncludeTestSetup4()
    {
        DirectoryConfiguration filterDirConfiguration = new();

        filterDirConfiguration.Exclude("/a");
        filterDirConfiguration.Include("");
        filterDirConfiguration.Exclude("/b/d");

        Static.DirectoryCfgNode staticDirConfiguration = GetStaticLayerDirConfiguration();

        var builder = InProcVolumeBuilder.CreateBuilder()
           .WithTestPluginAdapter()
           .WithEmptyLocalLayer()
           .WithFilterLayer("cfg0", filterDirConfiguration, null)
           .WithStaticLayer("cfg1", null, staticDirConfiguration)
           .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "VV") + TestCaseBase.GetTestSpecificPath())
           .WithTestCaseStorageRoot()
           .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder!.BuildVolume();
    }

    public static Adapters.Common.IVirtualVolume ExcludeTestSetup()
    {
        DirectoryConfiguration filterDirConfiguration = new();

        // filterDirConfiguration.Exclude("/a");
        filterDirConfiguration.Exclude("/a/b/c");
        filterDirConfiguration.Exclude("/b");

        Static.DirectoryCfgNode staticDirConfiguration = GetStaticLayerDirConfiguration();

        var builder = InProcVolumeBuilder.CreateBuilder()
           .WithTestPluginAdapter()
           .WithEmptyLocalLayer()
           .WithFilterLayer("cfg0", filterDirConfiguration, null)
           .WithStaticLayer("cfg1", null, staticDirConfiguration)
           .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "VV") + TestCaseBase.GetTestSpecificPath())
           .WithTestCaseStorageRoot()
           .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder!.BuildVolume();
    }

    private static Static.DirectoryCfgNode GetStaticLayerDirConfiguration()
    {
        return new()
        {
            ID = 1,
            Name = null,
            Children =
               [
                   new Static.DirectoryCfgNode()
                   {
                       ID = 2,
                       Name = "a",
                       Children =
                       [
                           new Static.DirectoryCfgNode()
                           {
                               ID = 3,
                               Name = "b",
                               Children =
                               [
                                   new Static.FileCfgNode()
                                   {
                                       ID = 4,
                                       Name = "c",
                                   },
                                   new Static.FileCfgNode()
                                   {
                                       ID = 35,
                                       Name = "d",
                                   },
                                   new Static.DirectoryCfgNode()
                                   {
                                       ID = 36,
                                       Name = "e",
                                       Children =
                                       [
                                           new Static.FileCfgNode()
                                           {
                                               ID = 41,
                                               Name = "c",
                                           },
                                           new Static.FileCfgNode()
                                           {
                                               ID = 42,
                                               Name = "d",
                                           }
                                       ]
                                   }
                               ]
                           },
                            new Static.DirectoryCfgNode()
                            {
                                ID = 56,
                                Name = "e",
                                Children =
                                [
                                    new Static.FileCfgNode()
                                    {
                                        ID = 51,
                                        Name = "c",
                                    },
                                    new Static.FileCfgNode()
                                    {
                                        ID = 52,
                                        Name = "d",
                                    }
                                ]
                            }
                       ]
                   },
                   new Static.DirectoryCfgNode()
                   {
                       ID =5,
                       Name = "b",
                       Children = [
                           new Static.FileCfgNode()
                           {
                               Name = "d",
                               ID = 6,
                               ContentType = Static.FileContentType.Random,
                               ContentLength = 4
                           }
                           ]
                   }
               ]
        };
    }
}