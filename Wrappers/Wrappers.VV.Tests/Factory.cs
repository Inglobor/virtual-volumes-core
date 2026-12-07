using Microsoft.VisualStudio.TestTools.UnitTesting;

using WW.VV.Api.Configuration;
using WW.VV.Core;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.Common;

namespace WW.VV.Wrappers.VV
{
    public static class Factory
    {
        public static uint CacheBlockCount = 4096;

        [TestSetup(Description = "Creates minimal wrapper with no pre-existing content", PlatformTag = "[VV]", ContentPlatform = ContentSource.VV)]
        [SetupProvision(SetupRequirements.EmptyWorkspace)]
        [SetupProvision(SetupRequirements.WriteableWorkspace)]
        public static VvApiContentAdapter CreateMinimalWrapper()
        {
            return CreateMinimalWrapperWithConfig(false);
        }
        public static VvApiContentAdapter CreateMinimalWrapperWithConfig(bool forceFrameApplicationOnExit)
        {
            VolumeConfigurationBuilder builder = new();

            builder.AddEmptyLocalLayer();
            builder.AddStoreConfiguration(forceFrameApplicationOnExit: forceFrameApplicationOnExit);

            WW.VV.Common.Configuration.Volume cfg = builder.GetConfiguration();
            WW.VV.Wrappers.VV.ConstructionContext context = new(configuration: cfg, cache: new(new WW.VV.Common.Configuration.Cache() { BlockCount = CacheBlockCount }, new Core.NullLogger()), storageRootPath: $"{TestCaseBase.GetGeneralTestRoot()}VV{TestCaseBase.GetTestSpecificPath()}");

            return context.BuildWrapper();
        }

        [TestSetup(PlatformTag = "[VV]")]
        [SetupProvision(SetupRequirements.Dir_AB)]
        [SetupProvision(SetupRequirements.File_ABC)]
        [SetupProvision(SetupRequirements.File_ABC_Textual)]
        [SetupProvision(SetupRequirements.Content_ABX)]
        [SetupProvision(SetupRequirements.WriteableWorkspace)]
        public static VvApiContentAdapter CreateWrapper_VV_Writeable_ABC()
        {
            WW.VV.Common.Configuration.Volume cfg = Dbg_CreateVolumeConfiguration_WriteLayer();
            WW.VV.Wrappers.VV.ConstructionContext context = new(configuration: cfg, storageRootPath: $"{TestCaseBase.GetGeneralTestRoot()}VV{TestCaseBase.GetTestSpecificPath()}");

            var wrapper = context.BuildWrapper();

            wrapper.CreateDirectory("/a", out ErrorCode error)?.Dispose();
            wrapper.CreateDirectory("/a/b", out ErrorCode error2)?.Dispose();
            wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Any, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode error3)?.Dispose();

            Assert.IsTrue(error == ErrorCode.Success);
            Assert.IsTrue(error2 == ErrorCode.Success);
            Assert.IsTrue(error3 == ErrorCode.Success);

            return wrapper;
        }
        private static WW.VV.Common.Configuration.Volume Dbg_CreateVolumeConfiguration_WriteLayer()
        {
            VolumeConfigurationBuilder builder = new();

            builder.AddEmptyLocalLayer();

            return builder.GetConfiguration();
        }

        [TestSetup(PlatformTag = "VV", ContentPlatform = ContentSource.VV)]
        [SetupProvision(SetupRequirements.Dir_AB)]
        [SetupProvision(SetupRequirements.File_ABC)]
        [SetupProvision(SetupRequirements.Content_ABX)]
        [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
        public static VvApiContentAdapter CreateWrapper_VV_Static_ABC()
        {
            WW.VV.Common.Configuration.Volume cfg = Aux_CreateVolumeConfiguration_StaticLayer();
            ConstructionContext context = new(configuration: cfg, storageRootPath: $"{TestCaseBase.GetGeneralTestRoot()}VV{TestCaseBase.GetTestSpecificPath()}");

            return context.BuildWrapper();
        }
        private static WW.VV.Common.Configuration.Volume Aux_CreateVolumeConfiguration_StaticLayer()
        {
            VolumeConfigurationBuilder builder = new();

            builder.AddLayer(new WW.VV.Layers.Static.Configuration("cfg1", "/a/b")
            {
                Content = new WW.VV.Layers.Static.DirectoryCfgNode()
                {
                    Name = "",
                    ID = 1,
                    Children = new List<WW.VV.Layers.Static.ObjectCfgNode>()
                    {
                        new WW.VV.Layers.Static.FileCfgNode()
                        {
                            Name = "c",
                            ID = 2,
                            ContentLength = 10,
                            ContentType = WW.VV.Layers.Static.FileContentType.Incremental
                        },
                        new WW.VV.Layers.Static.DirectoryCfgNode()
                        {
                            Name = "places",
                            ID = 3,
                            Children = new List<WW.VV.Layers.Static.ObjectCfgNode>()
                            {
                                new WW.VV.Layers.Static.FileCfgNode()
                                {
                                    Name = "Ost Guruth",
                                    ID = 4,
                                    ContentType = WW.VV.Layers.Static.FileContentType.Incremental,
                                    ContentLength = 5,
                                },
                                new WW.VV.Layers.Static.FileCfgNode()
                                {
                                    Name = "Osgiliath",
                                    ID = 5,
                                    ContentType = WW.VV.Layers.Static.FileContentType.Incremental,
                                    ContentLength = 50,
                                }
                            }
                        }
                    }
                }
            });

            return builder.GetConfiguration();
        }
        [TestSetup(PlatformTag = "VV")]
        [SetupProvision(SetupRequirements.Dir_AB)]
        [SetupProvision(SetupRequirements.File_ABC_Readonly)]
        [SetupProvision(SetupRequirements.Content_ABX)]
        [SetupProvision(SetupRequirements.WriteableWorkspace)]
        public static VvApiContentAdapter CreateWrapper_VV_Writeable_ABC_Readonly()
        {
            var wrapper = CreateWrapper_VV_Writeable_ABC();

            using var file = wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Any, CreationDisposition.OpenExisting, CreationOptions.Normal, out var error);

            Assert.IsNotNull(file);
            Assert.IsTrue(error == ErrorCode.Success);

            file.SetAttributes(FileAttributes.ReadOnly, out error);

            return wrapper;
        }

        [TestSetup(PlatformTag = "[VV]", ContentPlatform = ContentSource.VV)]
        [SetupProvision(SetupRequirements.Dir_AB)]
        [SetupProvision(SetupRequirements.File_ABC)]
        [SetupProvision(SetupRequirements.File_ABC_Textual)]
        [SetupProvision(SetupRequirements.Content_ABX)]
        [SetupProvision(SetupRequirements.Directory_AF)]
        [SetupProvision(SetupRequirements.WriteableWorkspace)]
        public static VvApiContentAdapter CreateWrapper_VV_Writeable_ABC_1()
        {
            WW.VV.Common.Configuration.Volume cfg = Dbg_CreateVolumeConfiguration_WriteLayer();
            ConstructionContext context = new(configuration: cfg, storageRootPath: $"{TestCaseBase.GetGeneralTestRoot()}VV{TestCaseBase.GetTestSpecificPath()}");

            var wrapper = context.BuildWrapper();

            wrapper.CreateDirectory("/a", out ErrorCode error)?.Dispose();
            wrapper.CreateDirectory("/a/b", out ErrorCode error2)?.Dispose();
            wrapper.CreateFile("/a/b/c", DesiredAccess.GenericWrite, DesiredShare.Any, CreationDisposition.CreateAlways, CreationOptions.Normal, out ErrorCode error3)?.Dispose();

            Assert.IsTrue(error == ErrorCode.Success);
            Assert.IsTrue(error2 == ErrorCode.Success);
            Assert.IsTrue(error3 == ErrorCode.Success);

            wrapper.CreateDirectory("/a/f", out error)?.Dispose();

            Assert.IsTrue(error == ErrorCode.Success);

            return wrapper;
        }
    }
}