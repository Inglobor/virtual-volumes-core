using WW.VV.Api.InProc;
using WW.VV.Api.Tests.Factories;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.VV;

namespace WW.VV.Layers.LocalMirror.Tests;

public static class Setups
{
    private static void CleanDirectory(string contentRoot)
    {
        if (Directory.Exists(contentRoot))
        {
            var files = Directory.EnumerateFiles(contentRoot, "*", SearchOption.AllDirectories);

            foreach (var file in files)
            {
                (new FileInfo(file)).Attributes = FileAttributes.Normal;
            }

            Directory.Delete(contentRoot, true);
        }

        Directory.CreateDirectory(contentRoot);
    }

    [TestSetup(PlatformTag = "VV", Description = "LM only, file /a/b/c, mount structure 1", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC)]
    [SetupProvision(SetupRequirements.File_ABC_Textual)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter CreateWrapper_VV_Static_ABC_1()
    {
        string contentRoot = GetTempMirrorSourcePath();

        CleanDirectory(contentRoot);

        File.WriteAllText(Path.Combine(contentRoot, "c"), "sample content");

        IInProcVolumeBuilder? builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
              .WithLocalMirrorLayer("cfg1", "/a/b", contentRoot)
              .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "Adapter") + TestCaseBase.GetTestSpecificPath())
              .WithTestCaseStorageRoot()
              .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder.BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "LM only, file /a/b/c, mount structure 2", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC)]
    [SetupProvision(SetupRequirements.File_ABC_Textual)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter CreateWrapper_VV_Static_ABC_2()
    {
        string contentRoot = GetTempMirrorSourcePath();

        CleanDirectory(contentRoot);

        Directory.CreateDirectory(Path.Combine(contentRoot, "a", "b"));
        File.WriteAllText(Path.Combine(contentRoot, "a", "b", "c"), "sample content\r\nHello World!");

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
              .WithLocalMirrorLayer("cfg1", "", contentRoot)
              .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "Adapter") + TestCaseBase.GetTestSpecificPath())
              .WithTestCaseStorageRoot()
              .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder.BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "LM only, RO file /a/b/c, mount structure 1", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter LM__ABC_RO__1()
    {
        string contentRoot = GetTempMirrorSourcePath();

        CleanDirectory(contentRoot);

        File.WriteAllText(Path.Combine(contentRoot, "c"), "sample content");
        File.SetAttributes(Path.Combine(contentRoot, "c"), FileAttributes.ReadOnly);

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
              .WithLocalMirrorLayer("cfg1", "/a/b", contentRoot)
              .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "Adapter") + TestCaseBase.GetTestSpecificPath())
              .WithTestCaseStorageRoot()
              .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder.BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "LM only, RO file /a/b/c, mount structure 2", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.NonWriteableWorkspace)]
    public static VvApiContentAdapter LM__ABC_RO__2()
    {
        string contentRoot = GetTempMirrorSourcePath();

        CleanDirectory(contentRoot);

        Directory.CreateDirectory(Path.Combine(contentRoot, "a", "b"));
        File.WriteAllText(Path.Combine(contentRoot, "a", "b", "c"), "sample content");
        File.SetAttributes(Path.Combine(contentRoot, "a", "b", "c"), FileAttributes.ReadOnly);

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
              .WithLocalMirrorLayer("cfg1", "", contentRoot)
              .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "Adapter") + TestCaseBase.GetTestSpecificPath())
              .WithTestCaseStorageRoot()
              .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder.BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "L+LM, file /a/b/c, mount structure 1", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC)]
    [SetupProvision(SetupRequirements.File_ABC_Textual)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.WriteableWorkspace)]
    public static VvApiContentAdapter LM_L__ABC__1()
    {
        string contentRoot = GetTempMirrorSourcePath();

        CleanDirectory(contentRoot);

        File.WriteAllText(Path.Combine(contentRoot, "c"), "sample content");

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
              .WithEmptyLocalLayer()
              .WithLocalMirrorLayer("cfg1", "/a/b", contentRoot)
              .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "Adapter") + TestCaseBase.GetTestSpecificPath())
              .WithTestCaseStorageRoot()
              .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder.BuildInternalContentAdapter();
    }

    [TestSetup(PlatformTag = "VV", Description = "L+LM, RO file /a/b/c, mount structure 1", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.WriteableWorkspace)]
    public static VvApiContentAdapter LM_L__ABC_RO__1()
    {
        string contentRoot = GetTempMirrorSourcePath();

        CleanDirectory(contentRoot);

        File.WriteAllText(Path.Combine(contentRoot, "c"), "sample content");
        File.SetAttributes(Path.Combine(contentRoot, "c"), FileAttributes.ReadOnly);

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
          .WithEmptyLocalLayer()
          .WithLocalMirrorLayer("cfg1", "/a/b", contentRoot)
          .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "Adapter") + TestCaseBase.GetTestSpecificPath())
          .WithTestCaseStorageRoot()
          .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder.BuildInternalContentAdapter();
    }

    private static string GetTempMirrorSourcePath()
    {
        return Path.Combine(TestCaseBase.GetGeneralTestRoot(), "Layers", " LM", "backend") + TestCaseBase.GetTestSpecificPath();
    }

    [TestSetup(PlatformTag = "VV", Description = "L+LM, RO file /a/b/c, RO file /a/b/d", ContentPlatform = ContentSource.VV)]
    [SetupProvision(SetupRequirements.Dir_AB)]
    [SetupProvision(SetupRequirements.File_ABC_Readonly)]
    [SetupProvision(SetupRequirements.Content_ABX)]
    [SetupProvision(SetupRequirements.File_ABD)]
    [SetupProvision(SetupRequirements.Object_ABD)]
    [SetupProvision(SetupRequirements.WriteableWorkspace)]
    public static VvApiContentAdapter LM_L__ABC_RO__2()
    {
        string contentRoot = GetTempMirrorSourcePath();

        CleanDirectory(contentRoot);

        Directory.CreateDirectory(Path.Combine(contentRoot, "a", "b"));
        File.WriteAllText(Path.Combine(contentRoot, "a", "b", "c"), "sample content");
        File.SetAttributes(Path.Combine(contentRoot, "a", "b", "c"), FileAttributes.ReadOnly);
        File.WriteAllText(Path.Combine(contentRoot, "a", "b", "d"), "sample content");

        var builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder()
          .WithEmptyLocalLayer()
          .WithLocalMirrorLayer("cfg1", null, contentRoot)
          .WithMountPath(Path.Combine(Path.GetTempPath(), "VV_Debug", "Adapter") + TestCaseBase.GetTestSpecificPath())
          .WithTestCaseStorageRoot()
          .WithLogger(TestCaseBase.Logger) as IInProcVolumeBuilder;

        return builder.BuildInternalContentAdapter();
    }
}
