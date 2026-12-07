using System.Reflection;
using System.Text;

using WW.VV.Tests.Common;

using Microsoft.Extensions.Logging;
using WW.VV.Common;
using WW.VV.Common.Serialization;

namespace WW.VV.Tests.Generator;

public class Generator
{
    private readonly ILogger m_Logger;

    public Generator(ILogger logger)
    {
        m_Logger = logger;
        m_ContentRoot = $@"{Assembly.GetExecutingAssembly().Location}\..\..\..\..\..\..\Tests\Generated\Content\";
    }

    private int m_Warnings = 0;
    private int m_Errors = 0;

    const string GeneratedContentRootArg = "ContentRoot";
    const string ConfigArg = "Config";

    const string ignoredPrefix = "WW.VV.";

    private readonly HashSet<TestCaseMetadata> m_TestCases = new();
    private readonly HashSet<TestSetupContext> m_TestSetups = new();

    private GeneratorConfiguration? m_GeneratorConfig;
    private string m_ContentRoot;

    public int Run(string[] args)
    {
        ParseArguments(args);

        System.Diagnostics.Debug.Assert(m_GeneratorConfig != null, "Config should be valid at this point");

        LoadTestSources();
        CheckDuplicateSetups();

        foreach (var config in m_GeneratorConfig.Entries)
        {
            string genRoot = $@"{m_ContentRoot}{Path.DirectorySeparatorChar}{config.LogicalPath}{Path.DirectorySeparatorChar}";

            if (System.IO.Directory.Exists(genRoot))
            {
                System.IO.Directory.Delete(genRoot, true);
            }

            foreach (var testCase in m_TestCases.Where(t => t.Valid))
            {
                string trimmedNamespacePath = (testCase.Namespace.StartsWith(ignoredPrefix) ? testCase.Namespace[ignoredPrefix.Length..] : testCase.Namespace);
                string testFileDirPath = $"{genRoot}{trimmedNamespacePath.Replace('.', '\\')}";
                string testFileName = $"{testCase.Method.Name}.cs";
                string fullTestFilePath = $"{testFileDirPath}\\{testFileName}";

                string testCaseLogicalPathPrefix = Path.Combine(config.LogicalPath ?? string.Empty, trimmedNamespacePath.Replace('.', Path.DirectorySeparatorChar), testCase.Method.Name).Replace('\\', '/');

                Console.WriteLine($"Writing '{testCaseLogicalPathPrefix}'...");

                StringBuilder testFileBody = new();

                testFileBody.AppendLine($"namespace {ignoredPrefix}Tests.Generated.{config.NamespacePrefix}{trimmedNamespacePath}");
                testFileBody.AppendLine("{");
                testFileBody.AppendLine("\t[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]");
                testFileBody.AppendLine($"\tpublic class {testCase.Method.Name}: WW.VV.Tests.Common.TestCaseBase");
                testFileBody.AppendLine("\t{");

                string sourceMethodLabel = testCase.Label ?? testCase.Method.Name;
                bool generatedAnything = false;

                var setups = m_TestSetups.Where(s => s.Valid & s.Setup.ContentPlatform == config.ContentSource && s.Setup.ExplicitTestsOnly == false);

                foreach (var setupContext in setups)
                {
                    // I care about:
                    // - What content source should be used for this config (VV vs. physical) -- governed by generator config vs. test setup
                    // - What OS is being targeted (Windows, Linux, ..) - governed by generation config
                    // - What front end is to be used (Native, VV, FUSE, ..)
                    // - What IO layer is to be used (Native, DotNet)
                    //
                    // Some combinations are not relevant/possible

                    if (testCase.IsCompatible(setupContext.Setup, Array.Empty<string>()) == false)
                    {
                        continue;
                    }

                    if (testCase.IsSupported(config.OS, config.OsIo) == false)
                    {
                        continue;
                    }

                    if ((setupContext.Setup.OS == TargetOS.None) || ((setupContext.Setup.OS != TargetOS.Any) && (config.OS & setupContext.Setup.OS) == 0))
                    {
                        continue;
                    }

                    (string fullSetupPath, string genSetupPath) = GetSetupPath(setupContext.Setup);
                    string testCaseLogicalPath = testCaseLogicalPathPrefix + "/" + genSetupPath.Replace('.', '_');

                    switch (config.ContentSource)
                    {
                        case ContentSource.PhysicalFileSystem:
                            {
                                switch (config.OsIo)
                                {
                                    case OsIoAdapter.Native:
                                        {
                                            if (config.OS != TargetOS.Windows)
                                            {
                                                // Windows Native -> go ahead
                                                if (TryGenerateTestForSetup_NativePosixApi(testCase, testFileBody, sourceMethodLabel, setupContext.Setup, config, testCaseLogicalPath))
                                                {
                                                    setupContext.OnUsed();
                                                    generatedAnything = true;
                                                }
                                            }
                                            else
                                            {
                                                // Windows Native -> go ahead
                                                if (TryGenerateTestForSetup_NativeWindowsApi(testCase, testFileBody, sourceMethodLabel, setupContext.Setup, config, testCaseLogicalPath))
                                                {
                                                    setupContext.OnUsed();
                                                    generatedAnything = true;
                                                }
                                            }

                                            break;
                                        }
                                    case OsIoAdapter.DotNet:
                                        {
                                            if (TryGenerateTestForSetup_AnyOs_DotNetApi(testCase, testFileBody, sourceMethodLabel, setupContext.Setup, config, testCaseLogicalPath))
                                            {
                                                setupContext.OnUsed();
                                                generatedAnything = true;
                                            }
                                        }

                                        break;

                                    default:
                                        LogError($"Unsupported IO implementation mode '{config.OsIo}'");
                                        break;
                                }
                            }

                            break;

                        case ContentSource.VV:
                            {
                                generatedAnything |= TryGenerateTestForVirtualContent(config, testCase, testFileBody, sourceMethodLabel, setupContext, testCaseLogicalPath);
                            }

                            break;

                        default:
                            LogError($"Unsupported content source '{config.ContentSource}'");
                            break;
                    }
                }

                testFileBody.AppendLine("\t}");
                testFileBody.AppendLine("}");

                if (generatedAnything)
                {
                    System.IO.Directory.CreateDirectory(testFileDirPath);
                    System.IO.File.WriteAllText(fullTestFilePath, testFileBody.ToString().ReplaceLineEndings("\n"));
                }
            }
        }

        ReportSummary();

        return 0;
    }

    protected virtual bool TryGenerateTestForVirtualContent(ConfigEntry config, TestCaseMetadata testCase, StringBuilder testFileBody, string sourceMethodLabel, TestSetupContext setupContext, string testCaseLogicalPath)
    {
        bool generatedAnything = false;

        switch (config.VolumeIo)
        {
            case "VV":
                {
                    generatedAnything = TryGenerateVvTest(config, testCase, testFileBody, sourceMethodLabel, generatedAnything, setupContext, testCaseLogicalPath);
                }

                break;

            default:
                LogError($"TODO: Unknown front end '{config.VolumeIo}'");
                break;
        }

        return generatedAnything;
    }

    private void ReportSummary()
    {
        foreach (var context in m_TestSetups.Where(t => (t.Valid == false)))
        {
            LogWarning($"Invalid test setup: '{context.Setup.FullName}'");
        }

        foreach (var context in m_TestSetups.Where(t => (t.Valid && (t.Used == false))))
        {
            LogWarning($"Unused test setup: '{context.Setup.FullName}'");
        }

        if (m_Warnings > 0)
        {
            LogWarning($"Completed with {m_Warnings} warning(s)");
        }

        if (m_Errors > 0)
        {
            LogError($"Completed with {m_Errors} error(s)");
        }
    }

    private void ParseArguments(string[] args)
    {
        if (args.Any(a => a.StartsWith($"-{GeneratedContentRootArg}=")))
        {
#pragma warning disable IDE0057 // Use range operator
            m_ContentRoot = args.First(a => a.StartsWith($"-{GeneratedContentRootArg}=")).Substring($"-{GeneratedContentRootArg}=".Length);
        }

        if (args.Any(a => a.StartsWith($"-{ConfigArg}=")))
        {
            string path = args.First(a => a.StartsWith($"-{ConfigArg}=")).Substring($"-{ConfigArg}=".Length);
#pragma warning restore IDE0057 // Use range operator

            m_GeneratorConfig = ObjectSerializer.DeserializeFromJson<GeneratorConfiguration>(path);
        }
        else
        {
            m_GeneratorConfig = GeneratorConfiguration.Default;
        }
    }

    private void LoadTestSources()
    {
        // At this point there are no other test assemblies loaded, no reason for it. Either load those or enum/probe everything next to current assembly, or go through a list. I'm after all methods attributed with "TestCase" or "TestSetup", pretty much.
        HashSet<Assembly> assemblies = new();

        WW.VV.Tests.Integration.Default.Registrar.RegisterTestSources(assemblies);
        WW.VV.Tests.Core.Registrar.RegisterTestSources(assemblies);

        // Now I have all assemblies to search for attributes - I'm after public methods marked with "TestCase" attribute
        foreach (var assembly in assemblies)
        {
            foreach (var type in assembly.GetTypes().Where(t => t.IsClass))
            {
                foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    var testCaseAttribute = method.GetCustomAttributes(false).OfType<WW.VV.Tests.Common.Attributes.TestCaseAttribute>().FirstOrDefault();

                    if (testCaseAttribute != null)
                    {
                        m_TestCases.Add(new(method));
                    }

                    var testSetupAttribute = method.GetCustomAttributes(false).OfType<WW.VV.Tests.Common.Attributes.TestSetupAttribute>().FirstOrDefault();

                    if (testSetupAttribute != null)
                    {
                        m_TestSetups.Add(new(new(method)));
                    }
                }
            }
        }

        Console.WriteLine($"Test cases:");

        foreach (var testCase in m_TestCases)
        {
            if (testCase.Method.IsPublic == false)
            {
                LogWarning($"'{testCase.Method.ReflectedType!.FullName}.{testCase.Method.Name}' is not public -> skipping");
            }
            else if (testCase.Method.IsStatic == false)
            {
                LogWarning($"'{testCase.Method.ReflectedType!.FullName}.{testCase.Method.Name}' is not static -> skipping");
            }
            else
            {
                Console.WriteLine($"{testCase}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Test setups:");

        foreach (var testSetup in m_TestSetups)
        {
            if (testSetup.Setup.Method.IsPublic == false)
            {
                LogWarning($"'{testSetup.Setup.FullName}' is not public -> skipping");
            }
            else if (testSetup.Setup.Method.IsStatic == false)
            {
                LogWarning($"'{testSetup.Setup.FullName}' is not static -> skipping");
            }
            else
            {
                Console.WriteLine($"{testSetup}: inferred backend platform: {testSetup.Setup.Platform}");
            }

            if (testSetup.Setup.ContentPlatform == ContentSource.Unknown)
            {
                LogError($"Could not infer content platform for '{testSetup.Setup.FullName}'");
            }

            if (testSetup.Setup.Platform == WW.VV.Tests.Common.VolumeIoAdapter.Unknown)
            {
                LogWarning($"Could not infer backend platform for '{testSetup.Setup.FullName}'");
            }
        }
    }

    private bool TryGenerateVvTest(ConfigEntry config, TestCaseMetadata testCase, StringBuilder testFileBody, string sourceMethodLabel, bool generatedAnything, TestSetupContext setupContext, string logicalPath)
    {
        if (config.OsIo != OsIoAdapter.None)
        {
            // TODO Move this check to upper code, should not happen in this loop
            LogError("Unexpected generation setup - explicit IO layer on VV frontend");
        }
        else if (config.ContentSource == ContentSource.PhysicalFileSystem)
        {
            // TODO Move this check to upper code, should not happen in this loop
            LogError("Unexpected generation setup - native content source on VV frontend");
        }
        else
        {
            (string fullSetupPath, string genSetupPath) = GetSetupPath(setupContext.Setup);
            string testLabel;

            if (setupContext.Setup.Platform == WW.VV.Tests.Common.VolumeIoAdapter.Unknown)
            {
                testLabel = (setupContext.Setup.PlatformTag == null) ? $"{sourceMethodLabel}" : $"{setupContext.Setup.PlatformTag} {sourceMethodLabel}";
            }
            else
            {
                testLabel = $"[{setupContext.Setup.Platform}] {sourceMethodLabel}";
            }

            string customizationTagArg = ((testCase.Customization == null) ? string.Empty : $", new global::{testCase.Namespace}.{testCase.Customization.Type.Name}()");

            // Note: Disregarding platform, this should work everywhere as it is sw-only

            if ((config.OS & TargetOS.Linux) == TargetOS.Linux)
            {
                testFileBody.AppendLine($"\t\t[System.Runtime.Versioning.SupportedOSPlatform(\"linux\")]");
            }

            if ((config.OS & TargetOS.Windows) == TargetOS.Windows)
            {
                testFileBody.AppendLine($"\t\t[System.Runtime.Versioning.SupportedOSPlatform(\"windows\")]");
            }

            testFileBody.AppendLine($"\t\t[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod(DisplayName = \"{testLabel}\")]");
            testFileBody.AppendLine($"\t\t[WW.VV.Tests.Common.Attributes.Generated(LogicalPath=\"{logicalPath}\")]");
            testFileBody.AppendLine($"\t\tpublic void {genSetupPath.Replace('.', '_')}()");
            testFileBody.AppendLine("\t\t{");
            testFileBody.AppendLine("\t\t\tusing (new global::WW.VV.Tests.Common.TestMonitoringScope())");
            testFileBody.AppendLine("\t\t\t{");

            testFileBody.AppendLine($"\t\t\t\tRunTest(global::{testCase.FullPath}, global::{fullSetupPath}{customizationTagArg});");

            testFileBody.AppendLine("\t\t\t}");
            testFileBody.AppendLine("\t\t}");

            Console.WriteLine($"\tAdding '{genSetupPath.Replace('.', '_')}'...");

            setupContext.OnUsed();
            generatedAnything = true;
        }

        return generatedAnything;
    }

    private void CheckDuplicateSetups()
    {
        var setupGroups = m_TestSetups.GroupBy(s => s.Setup.ContentPlatform);

        foreach (var group in setupGroups)
        {
            LogInfo($"Probing duplicates among '{group.Key}' backends...");

            switch (group.Key)
            {
                // TODO
                case ContentSource.PhysicalFileSystem:
                    CheckDuplicateSetups_NTFS(group.Select(t => t.Setup).ToList());

                    break;

                case ContentSource.VV:
                    CheckDuplicateSetups_VV(group.Select(t => t.Setup).ToList());

                    break;

                default:
                    LogWarning($"Don't know how to probe duplicates among '{group.Key}' backends.");

                    break;
            }
        }

        Console.WriteLine();
    }

    private void CheckDuplicateSetups_VV(List<WW.VV.Tests.Common.TestSetupMetadata> setups)
    {
        List<VVBackendDuplicityCheckContext> contxts = new();

        foreach (var setup in setups)
        {
            try
            {
                var wrapper = SetupInvocationDummy.InvokeFactory(setup.Method);

                if (setup.Unique)
                {
                    (wrapper as IDisposable)?.Dispose();

                    continue;
                }

                if (wrapper is not Wrappers.VV.VvApiContentAdapter vvWrapper)
                {
                    LogWarning($"Backend setup '{setup.FullName}' does not generate '{nameof(Wrappers.VV.VvFileSystemWrapper)}' backend wrapper, skipping from duplicity check.");

                    (wrapper as IDisposable)?.Dispose();

                    continue;
                }

                contxts.Add(new VVBackendDuplicityCheckContext(setup, vvWrapper.GetDbgVolumeDescriptor()));
                (wrapper as IDisposable)?.Dispose();

                LogInfo($"\tInvoked '{setup.FullName}'..");
            }
            catch (Exception error)
            {
                LogWarning($"\tCould not construct '{setup.FullName}': {error}");
            }
        }

        for (int index = 1; index < contxts.Count; ++index)
        {
            var current = contxts[index];

            for (int checkIndex = 0; checkIndex < index; ++checkIndex)
            {
                var image = contxts[checkIndex];

                if (image.IsDuplicate)
                {
                    continue;
                }

                LogInfo($"Comparing '{image.SetupMetadata.FullName}' and '{current.SetupMetadata.FullName}'");

                if (image.VolumeMetadata.Equals(current.VolumeMetadata))
                {
                    current.IsDuplicate = true;

                    LogWarning($"Factories '{image.SetupMetadata.FullName}' and '{current.SetupMetadata.FullName}' seem the same (the same objects, the same object attributes). Evaluate their content and/or make comparison more accurate.");

                    break;
                }
            }
        }
    }

    [Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
    static class SetupInvocationDummy
    {
        [Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]
        public static object InvokeFactory(MethodInfo method)
        {
            return (method.Invoke(null, null))!;
        }
    }

    class NtfsBackedDuplicityCheckContext
    {
        public NtfsBackedDuplicityCheckContext(List<System.IO.FileSystemInfo> fileSystemInfos, WW.VV.Tests.Common.TestSetupMetadata setup)
        {
            Infos = fileSystemInfos;
            SetupMetadata = setup;
        }

        public WW.VV.Tests.Common.TestSetupMetadata SetupMetadata { get; init; }
        public List<System.IO.FileSystemInfo> Infos { get; init; }

        public bool IsDuplicate { get; internal set; }
    }
    class VVBackendDuplicityCheckContext
    {
        public VVBackendDuplicityCheckContext(WW.VV.Tests.Common.TestSetupMetadata setup, WW.VV.Common.DbgVolumeDescriptor dbgVolumeDescriptor)
        {
            SetupMetadata = setup;
            VolumeMetadata = dbgVolumeDescriptor;
        }

        public WW.VV.Tests.Common.TestSetupMetadata SetupMetadata { get; init; }
        public DbgVolumeDescriptor VolumeMetadata { get; init; }

        public bool IsDuplicate { get; internal set; }
    }

    private void CheckDuplicateSetups_NTFS(List<WW.VV.Tests.Common.TestSetupMetadata> setups)
    {
        List<NtfsBackedDuplicityCheckContext> contxts = new();

        foreach (var setup in setups)
        {
            var wrapper = SetupInvocationDummy.InvokeFactory(setup.Method);

            if (wrapper is not Wrappers.NTFS.WinApiContentAdapter ntfsWrapper)
            {
                LogWarning($"Backend setup '{setup.FullName}' does not generate '{nameof(Wrappers.NTFS.NtfsFileSystemWrapper)}' backend wrapper, skipping from duplicity check.");

                (wrapper as IDisposable)?.Dispose();

                continue;
            }

            if (setup.Unique)
            {
                (wrapper as IDisposable)?.Dispose();

                continue;
            }

            var infos = (new System.IO.DirectoryInfo(ntfsWrapper.Root)).EnumerateFileSystemInfos("*", System.IO.SearchOption.AllDirectories);

            contxts.Add(new NtfsBackedDuplicityCheckContext(infos.OrderBy(info => info.FullName).ToList(), setup));
            (wrapper as IDisposable)?.Dispose();

            LogInfo($"\tInvoked '{setup.FullName}'..");
        }

        foreach (var setupGroup in contxts.GroupBy(c => c.Infos.Count))
        {
            if (setupGroup.Count() == 1)
            {
                LogInfo($"\tBackend wrapper factory '{setupGroup.First().SetupMetadata.FullName}': only factory with '{setupGroup.Key}' file system entries");
            }
            else
            {
                LogInfo($"\tBackend wrapper factories '{string.Join(", ", setupGroup.Select(s => s.SetupMetadata.FullName))}' ({setupGroup.Count()}): all of those have '{setupGroup.Key}' file system entries, comparing..");

                for (int setupIndex = 1; setupIndex < setupGroup.Count(); ++setupIndex)
                {
                    var current = setupGroup.Skip(setupIndex).First();

                    for (int checkIndex = 0; checkIndex < setupIndex; ++checkIndex)
                    {
                        var image = setupGroup.Skip(checkIndex).First();

                        if (image.IsDuplicate)
                        {
                            continue;
                        }

                        LogInfo($"Comparing '{image.SetupMetadata.FullName}' and '{current.SetupMetadata.FullName}'");

                        if (CompareContexts(current, image) == false)
                        {
                            current.IsDuplicate = true;

                            LogWarning($"Factories '{image.SetupMetadata.FullName}' and '{current.SetupMetadata.FullName}' seem the same (the same objects, the same object attributes). Evaluate their content and/or make comparison more accurate.");

                            break;
                        }
                    }
                }
            }
        }
    }

    private bool CompareContexts(NtfsBackedDuplicityCheckContext target, NtfsBackedDuplicityCheckContext image)
    {
        for (int fsoIndex = 0; fsoIndex < image.Infos.Count; ++fsoIndex)
        {
            var targetEntry = target.Infos[fsoIndex];
            var imageEntry = image.Infos[fsoIndex];

            if (string.Compare(imageEntry.FullName, target.Infos[fsoIndex].FullName, true) != 0)
            {
                LogInfo($"\t{fsoIndex}-th ordered object paths do not match ('{imageEntry.FullName}' and '{target.Infos[fsoIndex].FullName}') -> factories considered different");

                return true;
            }

            if (imageEntry.Attributes != target.Infos[fsoIndex].Attributes)
            {
                LogInfo($"\t{fsoIndex}-th ordered object attributes do not match ('{imageEntry.FullName}': '{imageEntry.Attributes}' and '{target.Infos[fsoIndex].Attributes}' )-> factories considered different");

                return true;
            }

            if (imageEntry is System.IO.FileInfo imageFileEntry)
            {
                if (targetEntry is not System.IO.FileInfo targetFileEntry)
                {
                    LogWarning($"Unexpected: {imageEntry.FullName} is not file in '{target.SetupMetadata.FullName}'");

                    continue;
                }

                if (imageFileEntry.Length != targetFileEntry.Length)
                {
                    LogInfo($"\t'{imageEntry.FullName}' lengths do not match ('{imageFileEntry.Length}' and '{targetFileEntry.Length}' )-> factories considered different");

                    return true;
                }

                // Else what, compare content? I'd need to have it available upfront, the context is gone by now
                //byte[] imageBytes = System.IO.File.ReadAllBytes(imageFileEntry.FullName
            }
        }

        return false;
    }

    private bool TryGenerateTestForSetup_NativeWindowsApi(WW.VV.Tests.Common.TestCaseMetadata testCase, StringBuilder testFileBody, string sourceMethodLabel, WW.VV.Tests.Common.TestSetupMetadata setup, ConfigEntry config, string logicalPath)
    {
        if (testCase.IsCompatible(setup, Array.Empty<string>()) == false)
        {
            return false;
        }

        (string fullSetupPath, string genSetupPath) = GetSetupPath(setup);
        string testLabel;

        if (setup.Platform == WW.VV.Tests.Common.VolumeIoAdapter.Unknown)
        {
            testLabel = (setup.PlatformTag == null) ? $"{sourceMethodLabel}" : $"{setup.PlatformTag} {sourceMethodLabel}";
        }
        else
        {
            testLabel = $"[{setup.Platform}] {sourceMethodLabel}";
        }

        string customizationTagArg = ((testCase.Customization == null) ? string.Empty : $", new global::{testCase.Namespace}.{testCase.Customization.Type.Name}()");

        if ((config.OS & TargetOS.Windows) == TargetOS.Windows)
        {
            testFileBody.AppendLine($"\t[System.Runtime.Versioning.SupportedOSPlatform(\"windows\")]");
        }

        testFileBody.AppendLine($"\t\t[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod(DisplayName = \"{testLabel}\")]");
        testFileBody.AppendLine($"\t\t[WW.VV.Tests.Common.Attributes.Generated(LogicalPath=\"{logicalPath}\")]");
        testFileBody.AppendLine($"\t\tpublic void {genSetupPath.Replace('.', '_')}()");
        testFileBody.AppendLine("\t\t{");
        testFileBody.AppendLine("\t\t\tusing (new global::WW.VV.Tests.Common.TestMonitoringScope())");
        testFileBody.AppendLine("\t\t\t{");

        testFileBody.AppendLine($"\t\t\t\tRunTest(global::{testCase.FullPath}, () => new global::WW.VV.Wrappers.NTFS.{nameof(Wrappers.NTFS.NtfsFileSystemWrapperX)}(global::{fullSetupPath}()){customizationTagArg});");
        testFileBody.AppendLine("\t\t\t}");
        testFileBody.AppendLine("\t\t}");

        Console.WriteLine($"\tAdding '{genSetupPath.Replace('.', '_')}'...");

        return true;
    }

    private bool TryGenerateTestForSetup_NativePosixApi(WW.VV.Tests.Common.TestCaseMetadata testCase, StringBuilder testFileBody, string sourceMethodLabel, WW.VV.Tests.Common.TestSetupMetadata setup, ConfigEntry config, string logicalPath)
    {
        if (testCase.IsCompatible(setup, Array.Empty<string>()) == false)
        {
            return false;
        }

        (string fullSetupPath, string genSetupPath) = GetSetupPath(setup);
        string testLabel;

        if (setup.Platform == WW.VV.Tests.Common.VolumeIoAdapter.Unknown)
        {
            testLabel = (setup.PlatformTag == null) ? $"{sourceMethodLabel}" : $"{setup.PlatformTag} {sourceMethodLabel}";
        }
        else
        {
            testLabel = $"[{setup.Platform}] {sourceMethodLabel}";
        }

        string customizationTagArg = ((testCase.Customization == null) ? string.Empty : $", new global::{testCase.Namespace}.{testCase.Customization.Type.Name}()");

        if ((config.OS & TargetOS.Linux) == TargetOS.Linux)
        {
            testFileBody.AppendLine($"\t[System.Runtime.Versioning.SupportedOSPlatform(\"linux\")]");
        }

        testFileBody.AppendLine($"\t\t[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod(DisplayName = \"{testLabel}\")]");
        testFileBody.AppendLine($"\t\t[WW.VV.Tests.Common.Attributes.Generated(LogicalPath=\"{logicalPath}\")]");
        testFileBody.AppendLine($"\t\tpublic void {genSetupPath.Replace('.', '_')}()");
        testFileBody.AppendLine("\t\t{");
        testFileBody.AppendLine("\t\t\tusing (new global::WW.VV.Tests.Common.TestMonitoringScope())");
        testFileBody.AppendLine("\t\t\t{");

        testFileBody.AppendLine($"\t\t\t\tRunTest(global::{testCase.FullPath}, () => new global::WW.VV.Wrappers.POSIX.{nameof(Wrappers.POSIX.PosixFileSystemWrapper)}(global::{fullSetupPath}()){customizationTagArg});");
        testFileBody.AppendLine("\t\t\t}");
        testFileBody.AppendLine("\t\t}");

        Console.WriteLine($"\tAdding '{genSetupPath.Replace('.', '_')}'...");

        return true;
    }

    private bool TryGenerateTestForSetup_AnyOs_DotNetApi(WW.VV.Tests.Common.TestCaseMetadata testCase, StringBuilder testFileBody, string sourceMethodLabel, WW.VV.Tests.Common.TestSetupMetadata setup, ConfigEntry config, string logicalPath)
    {
        if ((config.OS != TargetOS.Windows) && (testCase.Tokens.Any(t => t.Token == WW.VV.Tests.Common.Attributes.SetupRequirements.IsWinAPICompatible)))
        {
            return false;
        }

        if (testCase.IsCompatible(setup, Array.Empty<string>()) == false)
        {
            return false;
        }

        (string fullSetupPath, string genSetupPath) = GetSetupPath(setup);
        string testLabel;

        if (setup.Platform == WW.VV.Tests.Common.VolumeIoAdapter.Unknown)
        {
            testLabel = (setup.PlatformTag == null) ? $"{sourceMethodLabel}" : $"{setup.PlatformTag} {sourceMethodLabel}";
        }
        else
        {
            testLabel = $"[{setup.Platform}] {sourceMethodLabel}";
        }

        string customizationTagArg = ((testCase.Customization == null) ? string.Empty : $", new global::{testCase.Namespace}.{testCase.Customization.Type.Name}()");

        if ((config.OS & TargetOS.Windows) == TargetOS.Windows)
        {
            testFileBody.AppendLine($"\t[System.Runtime.Versioning.SupportedOSPlatform(\"windows\")]");
        }

        if ((config.OS & TargetOS.Linux) == TargetOS.Linux)
        {
            testFileBody.AppendLine($"\t[System.Runtime.Versioning.SupportedOSPlatform(\"linux\")]");
        }

        testFileBody.AppendLine($"\t\t[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod(DisplayName = \"{testLabel}\")]");
        testFileBody.AppendLine($"\t\t[WW.VV.Tests.Common.Attributes.Generated(LogicalPath=\"{logicalPath}\")]");
        testFileBody.AppendLine($"\t\tpublic void {genSetupPath.Replace('.', '_')}()");
        testFileBody.AppendLine("\t\t{");
        testFileBody.AppendLine("\t\t\tusing (new global::WW.VV.Tests.Common.TestMonitoringScope())");
        testFileBody.AppendLine("\t\t\t{");
        testFileBody.AppendLine($"\t\t\t\tRunTest(global::{testCase.FullPath}, () => new global::WW.VV.Wrappers.NTFS.{nameof(Wrappers.NTFS.DotNetFileSystemWrapper)}(global::{fullSetupPath}()){customizationTagArg});");
        testFileBody.AppendLine("\t\t\t}");
        testFileBody.AppendLine("\t\t}");

        Console.WriteLine($"\tAdding '{genSetupPath.Replace('.', '_')}'...");

        return true;
    }

    protected static (string fullSetupPath, string genSetupPath) GetSetupPath(TestSetupMetadata setup)
    {
        string fullSetupPath = $"{setup.FullName}";
        string genSetupPath = fullSetupPath.StartsWith(ignoredPrefix) ? fullSetupPath[ignoredPrefix.Length..] : fullSetupPath;

        return (fullSetupPath, genSetupPath);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2254:Template should be a static expression", Justification = "Infrastructure - error logging wrapper")]
    protected void LogError(string message)
    {
        var color = Console.ForegroundColor;

        Console.ForegroundColor = ConsoleColor.Red;
        // Console.Error.WriteLine(message);
        Console.ForegroundColor = color;

        m_Logger.LogError(message);

        m_Errors++;
    }
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2254:Template should be a static expression", Justification = "Infrastructure - warning logging wrapper")]
    private void LogWarning(string message)
    {
        var color = Console.ForegroundColor;

        Console.ForegroundColor = ConsoleColor.Yellow;
        // Console.Error.WriteLine(message);
        Console.ForegroundColor = color;

        m_Logger.LogWarning(message);

        m_Warnings++;
    }
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2254:Template should be a static expression", Justification = "Infrastructure - logging wrapper")]
    private void LogInfo(string message)
    {
        // Console.WriteLine(message);

        m_Logger.LogInformation(message);
    }
}

public class TestSetupContext
{
    public WW.VV.Tests.Common.TestSetupMetadata Setup { get; init; }

    public TestSetupContext(TestSetupMetadata setup)
    {
        Setup = setup;
    }

    public bool Used { get; private set; }
    public bool Valid => Setup.Valid;

    public void OnUsed()
    {
        Used = true;
    }
}