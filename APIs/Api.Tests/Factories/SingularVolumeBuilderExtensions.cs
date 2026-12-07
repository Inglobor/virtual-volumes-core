using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Adapters.Common;
using WW.VV.Api.Factories;
using WW.VV.Api.InProc;
using WW.VV.Tests.Common;

namespace WW.VV.Api.Tests.Factories;

public static class SingularVolumeBuilderExtensions
{
    public static IVolumeBuilder WithTestCaseLogger(this IVolumeBuilder instance)
    {
        TestCaseBase.EnableLogging();

        return instance.WithLogger(TestCaseBase.Logger) ;
    }

    public static IVolumeBuilder WithTestCaseMountRoot(this IVolumeBuilder instance)
    {
        return instance.WithMountPath($"{Path.GetTempPath()}VV_Debug\\Adapter{TestCaseBase.GetTestSpecificPath()}");
    }

    public static IVolumeBuilder WithTestCaseStorageRoot(this IVolumeBuilder instance)
    {
        return instance.WithStorageRoot($"{TestCaseBase.GetGeneralTestRoot()}VV{TestCaseBase.GetTestSpecificPath()}");
    }

    public static IInProcVolumeBuilder WithTestPluginAdapter(this IInProcVolumeBuilder instance)
    {
        string path = Path.Combine(TestCaseBase.GetSolutionRootDirectory(), "Artifacts", "Server", "Plugins", "Adapters");
        var adapter = new WW.VV.Core.Plugins.Adapters.Manager(new Microsoft.Extensions.Logging.Abstractions.NullLogger<WW.VV.Core.Plugins.Adapters.Manager>(), path);

        adapter.RefreshLoadedPluginsAsync(CancellationToken.None);

        return instance.UseAdapterManager(adapter);
    }
}
