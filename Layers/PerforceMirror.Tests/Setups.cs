using System.Text;

using WW.VV.Api.Factories;
using WW.VV.Api.InProc;
using WW.VV.Api.Tests.Factories;
using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.Api.Managed;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Debug;
using WW.VV.Content.Perforce.ContentServer.Naive;
using WW.VV.Content.Perforce.ContentServer.Standard;
using WW.VV.Core;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.VV;

namespace WW.VV.Layers.PerforceMirror.Tests;

public partial class Setups
{
    [TestSetup(PlatformTag = "VV", Description = "PLM only, file /a/b/c, mount structure 1, content source 1", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC)]
    [SetupProvision(SetupRequirements.File_ABC_Textual)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter CreateWrapper_VV_Static_ABC_1()
    {
        DebugContentServer contentServer = new(Constants.LocalP4Server);

        contentServer.DefineContent(1, new DebugFile[] { new DebugFile("//test/test_content_2/c", 1, Encoding.Default.GetBytes("sample content")) });

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
           .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
            .WithPerforceMirrorLayer("cfg1", "/a/b", "//test/test_content_2", 20, readOnly: false)
            .WithMountPath($"{Path.GetTempPath()}VV_Debug\\VV{TestCaseBase.GetTestSpecificPath()}")
            .WithTestCaseStorageRoot()
            .WithLogger(TestCaseBase.Logger)
            .WithDevContentSource(contentServer.GetDebugSource()) as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
            .BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "PLM only, file /a/b/c, mount structure 2", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC)]
    [SetupProvision(SetupRequirements.File_ABC_Textual)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter CreateWrapper_VV_Static_ABC_2()
    {
        DebugContentServer contentServer = new(Constants.LocalP4Server);

        contentServer.DefineContent(1, new DebugFile[] { new DebugFile("//test/sample_content_1/a/b/c", 1, Encoding.Default.GetBytes("sample content")) });

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder();

        builder
            .WithTestPluginAdapter()
            .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
            .WithPerforceMirrorLayer("cfg1", "", "//test/sample_content_1", 100, readOnly: false)
            .WithMountPath($"{Path.GetTempPath()}VV_Debug\\VV{TestCaseBase.GetTestSpecificPath()}")
            .WithTestCaseStorageRoot()
            .WithLogger(TestCaseBase.Logger)
            .WithDevContentSource(contentServer.GetDebugSource());

        return builder.UseContentServer(contentServer)
            .BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "LM only, RO file /a/b/c, mount structure 1", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter LM__ABC_RO__1()
    {
        DebugContentServer contentServer = new(Constants.LocalP4Server);

        contentServer.DefineContent(1, new DebugFile[] { new DebugFile("//test/sample_content_2/c", 1, Encoding.Default.GetBytes("sample content")) });

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
            .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
            .WithPerforceMirrorLayer("cfg1", "/a/b", "//test/sample_content_2", 100, readOnly: true)
            .WithMountPath($"{Path.GetTempPath()}VV_Debug\\VV{TestCaseBase.GetTestSpecificPath()}")
            .WithTestCaseStorageRoot()
            .WithLogger(TestCaseBase.Logger)
            .WithDevContentSource(contentServer.GetDebugSource()) as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
            .BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "LM only, RO file /a/b/c, mount structure 2", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter LM__ABC_RO__2()
    {
        DebugContentServer contentServer = new(Constants.LocalP4Server);

        contentServer.DefineContent(1, new DebugFile[] { new DebugFile("//test/sample_content_1/a/b/c", 1, Encoding.Default.GetBytes("sample content")) });

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
            .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
            .WithPerforceMirrorLayer("cfg1", "", "//test/sample_content_1", 100, readOnly: true)
            .WithMountPath($"{Path.GetTempPath()}VV_Debug\\Adapter{TestCaseBase.GetTestSpecificPath()}")
            .WithTestCaseStorageRoot()
            .WithLogger(TestCaseBase.Logger)
            .WithDevContentSource(contentServer.GetDebugSource()) as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
            .BuildInternalContentAdapter();
    }


    [TestSetup(PlatformTag = "VV", Description = "LM only, RO file /a/b/c, mount structure 2, on-demand size", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter LM__ABC_RO__2_OnDemand()
    {
        DebugContentServer contentServer = new(Constants.LocalP4Server);

        contentServer.DefineContent(1, new DebugFile[] { new DebugFile("//test/sample_content_1/a/b/c", 1, Encoding.Default.GetBytes("sample content"), onDemandSize: true) });

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
            .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
            .WithPerforceMirrorLayer("cfg1", "", "//test/sample_content_1", 100, readOnly: true)
            .WithMountPath($"{Path.GetTempPath()}VV_Debug\\VV{TestCaseBase.GetTestSpecificPath()}")
            .WithTestCaseStorageRoot()
            .WithLogger(TestCaseBase.Logger)
            .WithDevContentSource(contentServer.GetDebugSource()) as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
            .BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "L+LM, file /a/b/c, mount structure 1", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC)]
    [SetupProvision(SetupRequirements.File_ABC_Textual)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.WriteableWorkspace)]
    public static VvApiContentAdapter LM_L__ABC__1()
    {
        DebugContentServer contentServer = new(Constants.LocalP4Server);

        contentServer.DefineContent(1, new DebugFile[] { new DebugFile("//test/sample_content_2/c", 1, Encoding.Default.GetBytes("sample content")) });

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
            .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
            .WithEmptyLocalLayer()
            .WithPerforceMirrorLayer("cfg1", "/a/b", "//test/sample_content_2", 100, readOnly: false)
            .WithMountPath($"{Path.GetTempPath()}VV_Debug\\VV{TestCaseBase.GetTestSpecificPath()}")
            .WithTestCaseStorageRoot()
            .WithLogger(TestCaseBase.Logger)
            .WithDevContentSource(contentServer.GetDebugSource()) as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
            .BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "L+LM, RO file /a/b/c, mount structure 1", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.WriteableWorkspace)]
    [SetupProvision(SetupRequirements.UnstableReadOnlyLayerObjectIDs)]
    public static VvApiContentAdapter LM_L__ABC_RO__1()
    {
        DebugContentServer contentServer = new(Constants.LocalP4Server);

        contentServer.DefineContent(1, new DebugFile[] { new DebugFile("//test/sample_content_2/c", 1, Encoding.Default.GetBytes("sample content")) });

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
            .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
            .WithEmptyLocalLayer()
            .WithPerforceMirrorLayer("cfg1", "/a/b", "//test/sample_content_2", 100, readOnly: true)
            .WithMountPath($"{Path.GetTempPath()}VV_Debug\\VV{TestCaseBase.GetTestSpecificPath()}")
            .WithTestCaseStorageRoot()
            .WithLogger(TestCaseBase.Logger)
            .WithDevContentSource(contentServer.GetDebugSource()) as IInProcVolumeBuilder;

        return builder.UseContentServer(contentServer)
            .BuildInternalContentAdapter();
    }

    ///////////////
    // Per-CS tests
    ///////////////

    [TestSetup(PlatformTag = "VV", Description = "L+LM, RO file /a/b/c, mount structure 1, Debug CS", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.File_ABC_TestContent1)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter LM_L__ABC_RO_TC1_CS1()
    {
        DebugContentServer contentServer = new(Constants.LocalP4Server);

        contentServer.DefineContent(1, new DebugFile[] { new DebugFile("//test/test_content_1/c", 1, SetupRequirements.TestContent1) });

        return LM_L__ABC_RO_TC1_Body(contentServer, ObjectNameProviderFactory.GetObjectNameProvider(), sources: new List<IContentSource>() { contentServer.GetDebugSource() });
    }

    [TestSetup(PlatformTag = "VV", Description = "L+LM, RO file /a/b/c, mount structure 1, Naive CS", ContentPlatform = ContentSource.VV, OS = TargetOS.Windows)]   // Windows only due to naive CS
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.File_ABC_TestContent1)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter LM_L__ABC_RO_TC1_CS2()
    {
        NaiveContentServer contentServer = new();

        return LM_L__ABC_RO_TC1_Body(contentServer, ObjectNameProviderFactory.GetObjectNameProvider(), remoteSources: new() { new ServerInformationSource(Constants.LocalP4Server, new ServerApi(TestCaseBase.Logger), TestCaseBase.Logger) });
    }

    [TestSetup(PlatformTag = "VV", Description = "L+LM, RO file /a/b/c, mount structure 1, standard CS", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.File_ABC_TestContent1)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter LM_L__ABC_RO_TC1_CS3()
    {
        var objectNameProvider = ObjectNameProviderFactory.GetObjectNameProvider();
        string contentServerRoot = Path.Combine(WW.VV.Layers.PerforceMirror.Tests.Constants.TestContentRoot, "Cs", "Root0");
        WW.VV.Content.Perforce.ContentServer.Standard.Server contentServer = new(contentServerRoot, TestCaseBase.Logger, objectNameProvider, new ServerApi(TestCaseBase.Logger));

        return LM_L__ABC_RO_TC1_Body(contentServer, objectNameProvider, remoteSources: new() { new ServerInformationSource(Constants.LocalP4Server, new ServerApi(TestCaseBase.Logger), TestCaseBase.Logger) });
    }

    [TestSetup(PlatformTag = "VV", Description = "L+LM, RO file /a/b/c, mount structure 1, standard CS with pre-generated source and without dynamic node queries.", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.File_ABC_TestContent1)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter LM_L__ABC_RO_TC1_CS4()
    {
        string contentServerRoot = Path.Combine(Constants.TestContentRoot, "Cs", "Root1");

        TestCaseBase.PrepareDirectory(contentServerRoot);

        IObjectNameProvider objectNameProvider = ObjectNameProviderFactory.GetObjectNameProvider();

        WW.VV.Content.Perforce.ContentServer.Standard.Server contentServer = new(contentServerRoot, TestCaseBase.Logger, objectNameProvider, new(TestCaseBase.Logger), new Content.Perforce.ContentServer.Settings());
        List<WW.VV.Content.Perforce.ContentServer.IContentSource> sources = new();

        using (ServerApi api = new())
        {
            sources.Add(WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist.Builder.ConstructSource(api, objectNameProvider, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/test_content_1", 100, CancellationToken.None));
            sources.Add(WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Builder.ConstructSource(api, objectNameProvider, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/test_content_1", 100, CancellationToken.None));
            sources.Add(WW.VV.Content.Perforce.ContentServer.Sources.SizesAtChangelist.Builder.ConstructStreamSource(api, objectNameProvider, Constants.LocalP4Server, Constants.LocalP4User, null, null, "//test/test_content_1", 100, CancellationToken.None));
        }

        return LM_L__ABC_RO_TC1_Body(contentServer, objectNameProvider, sources: sources);
    }

    private static VvApiContentAdapter LM_L__ABC_RO_TC1_Body(ILowLevelContentServer contentServer, IObjectNameProvider objectNameProvider, List<IContentSource>? sources = null, List<IRemoteContentSource>? remoteSources = null)
    {
        var builder = InProcVolumeBuilder.CreateBuilder()
           .WithObjectNameProvider(objectNameProvider)
           .WithP4Credentials(Constants.LocalP4Server, Constants.LocalP4User, null)
           .WithEmptyLocalLayer()
           .WithPerforceMirrorLayer("cfg1", "/a/b", "//test/test_content_1", 100, readOnly: true)
           .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "VV") + TestCaseBase.GetTestSpecificPath())
           .WithTestCaseStorageRoot()
           .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        builder.UseContentServer(contentServer, passOwnership: true);

        if (sources != null)
        {
            foreach (var source in sources)
            {
                builder.WithDevContentSource(source);
            }
        }

        if (remoteSources != null)
        {
            foreach (var source in remoteSources)
            {
                builder.WithDevContentSource(source);
            }
        }

        return builder.BuildInternalContentAdapter();
    }
}