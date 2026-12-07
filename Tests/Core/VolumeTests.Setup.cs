using WW.VV.Wrappers.VV;
using WW.VV.Api.Tests.Factories;
using WW.VV.Api.InProc;

namespace WW.VV.Core.Tests
{
    public partial class VolumeTests
    {
        private static VvApiContentAdapter CreateWrapper_VV_WriteLayer_Simple()
        {
            var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
               .WithEmptyLocalLayer()
               .WithTestCaseLogger()
               .WithTestCaseStorageRoot() as IInProcVolumeBuilder;

            return builder
               .BuildInternalContentAdapter();
        }

        private static VvApiContentAdapter CreateWrapper_VV_StaticLayer()
        {
            var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
               .WithStaticLayer("cfg1", "/a/b", new VV.Layers.Static.DirConfigurationBuilder()
                    .WithSelf("", 1)
                    .WithIncrementalFile("c", 2, 10)
                    .WithDir(new VV.Layers.Static.DirConfigurationBuilder()
                        .WithSelf("places", 3)
                        .WithIncrementalFile("Ost Guruth", 4, 5)
                        .WithIncrementalFile("Osgiliath", 5, 50)
                        .Construct())
                    .Construct())
               .WithTestCaseLogger()
               .WithTestCaseStorageRoot() as IInProcVolumeBuilder;

            return builder
               .BuildInternalContentAdapter();
        }
    }
}