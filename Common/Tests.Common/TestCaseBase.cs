using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Serilog;

using System.Diagnostics;
using System.Reflection;

using WW.VV.Tests.Common.Attributes;
using WW.VV.Wrappers.Common;

namespace WW.VV.Tests.Common
{

    // TODO: Move this
    public class NullLogger : Microsoft.Extensions.Logging.ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return false;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
        }

        public static readonly Microsoft.Extensions.Logging.ILogger Instance = new NullLogger();
    }

    public class TestCaseBase
    {
        public const float StandardVirtualizedPerformanceFactor = 1.0f / 0.8f;
        public const float StrictVirtualizedPerformanceFactor = 1.0f;

        public static Microsoft.Extensions.Logging.ILogger Logger { get; set; } = NullLogger.Instance;
        public static bool AllowFunctionalityRequiringInteractiveUser { get; set; } = false;

        public static void EnableLogging()
        {
            if (OperatingSystem.IsWindows())
            {
                // Log.Logger = new Serilog.LoggerConfiguration().WriteTo.Console().WriteTo.Seq("http://localhost:5341").CreateLogger();
                Log.Logger = new Serilog.LoggerConfiguration().WriteTo.Console().CreateLogger();
    
                // Keep this Windows only. Linux/FUSE tests tend to dive deep with FSW somehow, stalling in there

                var host = Host.CreateDefaultBuilder() // Initialising the Host 
                    .ConfigureServices(services =>
                    {
                        var serviceProvider = services.BuildServiceProvider();
                        var logger = serviceProvider.GetService<ILogger<TestCaseBase>>();

                        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger), logger);
                    })
                    .UseSerilog() // Add Serilog
                    .Build(); // Build the Host

                Logger = host.Services.GetService(typeof(Microsoft.Extensions.Logging.ILogger<TestCaseBase>)) as Microsoft.Extensions.Logging.ILogger ?? NullLogger.Instance;
            }
            else
            {
                Log.Logger = new Serilog.LoggerConfiguration().WriteTo.Console().WriteTo.File("/tmp/log").MinimumLevel.Verbose().CreateLogger();

                using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());

                Logger = loggerFactory.CreateLogger("Test");
            }

            Logger.LogInformation("[System] Log initialized");

            System.AppDomain.CurrentDomain.FirstChanceException += CurrentDomain_FirstChanceException;
        }

        private static List<string> s_IgnoredExceptions = new()
        {
            "Unable to read data from the transport connection: An existing connection was forcibly closed by the remote host..",
            "The operation was canceled."
        };

        private static void CurrentDomain_FirstChanceException(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
        {
            if (s_IgnoredExceptions.Contains(e.Exception.Message))
            {
                return;
            }

            Logger.LogWarning("First-chance exception observed: {exception}", e.Exception);
        }

        protected static void InvokeWrapperBasedTest(Action<IFileSystemWrapper> test, params IFileSystemWrapper[] wrappers)
        {
            foreach (var wrapper in wrappers)
            {
                test(wrapper);
                wrapper.Dispose();
            }
        }

        //        #error TODO: Use ITestContextFactory here instead
        protected static void RunTestNoCheck(Action<IFileSystemWrapper> test, Func<IFileSystemWrapper> factory, TestCustomizationBase? customization = null)
        {
            TestTimes times = new();

            RunTestInternal(test, factory, customization, ref times);
        }
        protected static void RunTestNoCheck(Action<ITestContext> test, ITestContextFactory factory, TestCustomizationBase? customization = null)
        {
            TestTimes times = new();

            RunTestInternal(test, factory, customization, ref times);
        }
        protected static void RunTestNoCheck(Action<IFileSystemWrapper> test, ITestContextFactory factory, TestCustomizationBase? customization = null)
        {
            TestTimes times = new();

            RunTestInternal(test, factory, customization, ref times);
        }

        private static void RunTestInternal(Action<IFileSystemWrapper> test, Func<IFileSystemWrapper> factory, TestCustomizationBase? customization, ref TestTimes times)
        {
            RunTestInternal(test, new WrapperBuilderTestContextFactory(factory), customization, ref times);
        }
        private static void RunTestInternal(Action<ITestContext> test, Func<IFileSystemWrapper> factory, TestCustomizationBase? customization, ref TestTimes times)
        {
            RunTestInternal(test, new WrapperBuilderTestContextFactory(factory), customization, ref times);
        }

        private static void RunTestInternal(Action<IFileSystemWrapper> test, ITestContextFactory factory, TestCustomizationBase? customization, ref TestTimes times)
        {
            System.Diagnostics.Stopwatch sw = new();

            sw.Start();

            {
                using ITestContext testContext = factory.BuildTestContext();
                
                IFileSystemWrapper wrapper = testContext.GetFileSystem();

                ClearWrapperFailure();
                wrapper.WrapperFailure += OnWrapperFailure;

                customization?.OnSetup(wrapper);
                times.Setup = sw.Elapsed;

                try
                {
                    test(wrapper);
                }
                finally
                {
                    times.Run = sw.Elapsed - times.Setup;

                    customization?.OnTearDown(wrapper);
                    wrapper.WrapperFailure -= OnWrapperFailure;
                    ResolveWrapperFailure();
                }
            }

            sw.Stop();
            times.TearDown = sw.Elapsed - times.Setup - times.Run;
        }
        private static void RunTestInternal(Action<ITestContext> test, ITestContextFactory factory, TestCustomizationBase? customization, ref TestTimes times)
        {
            System.Diagnostics.Stopwatch sw = new();

            sw.Start();

            {
                using ITestContext testContext = factory.BuildTestContext();

                IFileSystemWrapper wrapper = testContext.GetFileSystem();

                ClearWrapperFailure();
                wrapper.WrapperFailure += OnWrapperFailure;

                customization?.OnSetup(wrapper);
                times.Setup = sw.Elapsed;

                try
                {
                    test(testContext);
                }
                finally
                {
                    times.Run = sw.Elapsed - times.Setup;

                    customization?.OnTearDown(wrapper);
                    wrapper.WrapperFailure -= OnWrapperFailure;
                    ResolveWrapperFailure();
                }
            }

            sw.Stop();
            times.TearDown = sw.Elapsed - times.Setup - times.Run;
        }


#warning TODO Make this object-based
        private static bool m_WrapperFailureSeen = false;
        private static string m_WrapperFailureMessage;

        private static void ClearWrapperFailure()
        {
            m_WrapperFailureSeen = false;
        }
        private static void OnWrapperFailure(string message)
        {
            if (m_WrapperFailureSeen == false)
            {
                m_WrapperFailureSeen = true;
                m_WrapperFailureMessage = message;
            }
        }
        private static void ResolveWrapperFailure()
        {
            Debug.Assert((m_WrapperFailureSeen == false), m_WrapperFailureMessage);
        }

        public static string GetGeneralTestRoot()
        {
            return Path.Combine(System.IO.Path.GetTempPath(), "VV_Debug");
        }

        protected static void RunTest(Action<IFileSystemWrapper> test, Func<IFileSystemWrapper> wrapperFactory, TestCustomizationBase? customization = null)
        {
            CheckTestAttributes(test, wrapperFactory);
            RunTestNoCheck(test, wrapperFactory, customization);
        }
        protected static void RunTest(Action<IFileSystemWrapper> test, ITestContextFactory contextFactory, TestCustomizationBase? customization = null)
        {
            RunTestNoCheck(test, contextFactory, customization);
        }
        protected static void RunTest(Action<ITestContext> test, ITestContextFactory contextFactory, TestCustomizationBase? customization = null)
        {
            RunTestNoCheck(test, contextFactory, customization);
        }

        private static void CheckTestAttributes(Action<IFileSystemWrapper> test, Func<IFileSystemWrapper> wrapperFactory)
        {
            // Determine whether any parent method in the stack has Generated attribute and skip custom att checks if so
            var trace = new System.Diagnostics.StackTrace();

            foreach (var frame in trace.GetFrames())
            {
                var method = frame.GetMethod();

                try
                {
                    if (method!.CustomAttributes.Any(ca => ca.AttributeType == typeof(GeneratedAttribute)))
                    {
                        return;
                    }
                }
                catch (NotImplementedException)
                {
                }
            }

            if (test.Method.GetCustomAttributes(false).OfType<Attributes.TestCaseAttribute>().Any())
            {
                Assert.IsTrue(wrapperFactory.Method.GetCustomAttributes(false).OfType<Attributes.TestSetupAttribute>().Any(), $"Factory method '{wrapperFactory.GetType().AssemblyQualifiedName}' is not declared as providing test setup (no '{nameof(Attributes.TestSetupAttribute)}' attribute)");

                HashSet<string> provisions = new(wrapperFactory.Method.GetCustomAttributes(false).OfType<Attributes.SetupProvisionAttribute>().Select(a => a.RequirementToken));
                List<Attributes.SetupRequirementAttribute> conflictingRequirements = test.Method.GetCustomAttributes(false).OfType<Attributes.SetupRequirementAttribute>().Where(a => (((a.Inverse == false) && (provisions.Contains(a.RequirementToken) == false)) || ((a.Inverse) && (provisions.Contains(a.RequirementToken))))).ToList();

                Assert.IsFalse(conflictingRequirements.Any(), $"Factory method '{wrapperFactory.GetType().AssemblyQualifiedName}' does not match test requirements ({string.Join(", ", conflictingRequirements.Select(r => r.RequirementToken))})");
            }
        }

        private static readonly Random m_Rng = new();

        public static byte[] CreatePayload(int length)
        {
            var payload = new byte[length];

            m_Rng.NextBytes(payload);

            return payload;
        }

        /// <summary>
        /// Compares two byte sequences.
        /// </summary>
        /// <remarks>
        /// Found on SO.
        /// </remarks>
        protected static bool ByteArrayCompare(ReadOnlySpan<byte> a1, ReadOnlySpan<byte> a2)
        {
            return a1.SequenceEqual(a2);
        }

        protected static bool ByteArrayMatch(ReadOnlySpan<byte> a1, ReadOnlySpan<byte> a2)
        {
            if (a1.SequenceEqual(a2))
            {
                return true;
            }

            for (int index = 0; index < a1.Length; index++)
            {
                if (a1[index] != a2[index])
                {
                    System.Diagnostics.Debug.Assert(false, $"Mismatch at index '{index}': '{a1[index]}' vs. '{a2[index]}'");
                }
            }

            return false;
        }

        protected static (string Class, string Method) GetTestClassAndMethod()
        {
            var trace = new System.Diagnostics.StackTrace();

            foreach (var frame in trace.GetFrames())
            {
                var method = frame.GetMethod();

                try
                {
                    if (method!.CustomAttributes.Any(ca => ca.AttributeType == typeof(TestMethodAttribute)))
                    {
                        return (method.DeclaringType!.Name, method.Name);
                    }
                }
                catch
                {
                    // Ignore, continue up
                }
            }

            throw new InvalidOperationException("Invoked test stack query on non-test stack. Add 'TestMethod' attribute to the call site.");
        }

        protected static string? GetGeneratedLogicalPath()
        {
            var trace = new System.Diagnostics.StackTrace();

            foreach (var frame in trace.GetFrames())
            {
                var method = frame.GetMethod();

                if (method != null)
                {
                    var att = method.GetCustomAttribute<GeneratedAttribute>();

                    if (att != null)
                    {
                        return att.LogicalPath;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Generates string in form '\$(test class name)\$(test method name).
        /// </summary>
        public static string GetTestSpecificPath()
        {
            var logicalPath = GetGeneratedLogicalPath();

            if (string.IsNullOrWhiteSpace(logicalPath) == false)
            {
                return logicalPath;
            }

            var (Class, Method) = GetTestClassAndMethod();

            return $@"{System.IO.Path.DirectorySeparatorChar}{Class}{System.IO.Path.DirectorySeparatorChar}{Method}";
        }
        protected static TimeSpan RunTimedTest(Action<IFileSystemWrapper> test, Func<IFileSystemWrapper> factory, TestCustomizationBase? customization = null)
        {
            return RunTimedTest2(test, factory, customization).FullTime;
        }
        protected static TestTimes RunTimedTest2(Action<IFileSystemWrapper> test, Func<IFileSystemWrapper> factory, TestCustomizationBase? customization = null)
        {
            TestTimes times = new();

            RunTestInternal(test, factory, customization, ref times);

            return times;
        }

        protected static TestTimes RunTimedTest2(Action<IFileSystemWrapper> test, ITestContextFactory factory)
        {
            TestTimes times = new();

            RunTestInternal(test, factory, null, ref times);

            return times;
        }

        /// <summary>
        /// Obtains directory path of the solution. No trailing slash.
        /// </summary>
        /// <returns></returns>
        public static string GetSolutionRootDirectory()
        {
            string? currentDir = AppDomain.CurrentDomain.BaseDirectory;

            while (currentDir != null)
            {
                if (new DirectoryInfo(currentDir).GetFiles().Any(f => f.Name.EndsWith(".sln", StringComparison.OrdinalIgnoreCase)))
                {
                    return currentDir!;
                }

                currentDir = Path.GetDirectoryName(currentDir);
            }

            throw new InvalidOperationException("Running from unexpected directory tree");
        }

        protected static string GetMSBuildPath()
        {
            {
                string msbuildPath = @"c:\Program Files\Microsoft Visual Studio\18\Insiders\MSBuild\Current\Bin\MSBuild.exe";

                if (File.Exists(msbuildPath))
                {
                    return msbuildPath;
                }
            }

            {
                string msbuildPath = @"c:\Program Files\Microsoft Visual Studio\2022\Community\Msbuild\Current\Bin\MSBuild.exe";

                if (File.Exists(msbuildPath))
                {
                    return msbuildPath;
                }
            }

            {
                string msbuildPath = @"c:\Program Files\Microsoft Visual Studio\2022\Community\Msbuild\Current\Bin\MSBuild.exe";

                if (File.Exists(msbuildPath))
                {
                    return msbuildPath;
                }
            }

            {
                string msbuildPath = @"c:\Program Files\Microsoft Visual Studio\2022\Professional\Msbuild\Current\Bin\MSBuild.exe";

                if (File.Exists(msbuildPath))
                {
                    return msbuildPath;
                }
            }

            throw new InvalidOperationException("Unexpected environment, please extend MSBuild discovery code as necessary.");
        }

        //[TestCase(Label = "TODO: Do not use in test suites/fix")]
        public static void CreatePausedVolume(IFileSystemWrapper fileSystem)
        {
            // Copy stuff to temp space
            Console.WriteLine($"'Test' is paused, volume at '{fileSystem.Root}' can be used for test purposes. Press any key to terminate.");
            Console.ReadKey();
        }

        public static void RunPausedTest(Func<IFileSystemWrapper> wrapperFactory)
        {
            RunTest(CreatePausedVolume, wrapperFactory);
        }

        public static void PrepareDirectory(string path)
        {
            if (Directory.Exists(path))
            {
                DeepDeleteDirectory(path);
            }

            Directory.CreateDirectory(path);
        }

        private static void DeepDeleteDirectory(string path)
        {
            foreach (var entry in new DirectoryInfo(path).GetFileSystemInfos())
            {
                if (entry is FileInfo file)
                {
                    file.Attributes = FileAttributes.Normal;
                    file.Delete();
                }
                else if (entry is DirectoryInfo dir)
                {
                    DeepDeleteDirectory(dir.FullName);
                }
            }

            Directory.Delete(path, true);
        }
    }

    public struct TestTimes
    {
        public TimeSpan Setup { get; set; }
        public TimeSpan Run { get; set; }
        public TimeSpan TearDown { get; set; }
        public TimeSpan FullTime => Setup + Run + TearDown;
        public TimeSpan PostSetupTime => Run + TearDown;

        public override string ToString()
        {
            return $"{Setup}, {Run}, {TearDown}";
        }
    }

    public class TestRequirementMetadata
    {
        public string Token { get; private set; }
        public bool Inverted { get; private set; }

        public TestRequirementMetadata(string token, bool inverted)
        {
            Token = token;
            Inverted = inverted;
        }

        public override string ToString()
        {
            return (Inverted ? $"[NOT] {Token}" : Token);
        }
    }

    public class TestCaseEnvironment
    {
        public TargetOS? OS { get; set; }
        public OsIoAdapter? IoAdapter { get; set; }
    }

    public class TestCaseMetadata
    {
        public MethodInfo Method { get; init; }

        public TestCaseMetadata(MethodInfo method)
        {
            Method = method;

            m_Tokens = method.GetCustomAttributes<SetupRequirementAttribute>().Select(a => new TestRequirementMetadata(a.RequirementToken, a.Inverse)).ToList();
            m_Customization = method.GetCustomAttributes<SetupCustomizationAttribute>().Select(a => new SetupCustomizationMetadata(a.Type)).FirstOrDefault();

            var oses = method.GetCustomAttributes<TestCaseEnvironmentAttribute>().Select(a => new TestCaseEnvironment() { OS = a.OSIfSet, IoAdapter = a.IoAdapterIfSet });

            if (oses.Any())
            {
                m_TargetOses = oses.ToList();
            }
        }

        protected readonly List<TestRequirementMetadata> m_Tokens;
        protected readonly SetupCustomizationMetadata? m_Customization;

        private readonly List<TestCaseEnvironment> m_TargetOses;

        public IReadOnlyCollection<TestRequirementMetadata> Tokens => m_Tokens;
        public SetupCustomizationMetadata? Customization => m_Customization;

        public bool Valid => (Method.IsPublic && Method.IsStatic);
        public string FullPath => $"{Namespace}.{Method.Name}";
        public string Namespace => $"{Method.ReflectedType!.FullName}";

        public bool IsCompatible(TestSetupMetadata setup, string[] additionalProvisions)
        {
            foreach (var token in m_Tokens)
            {
                if (token.Inverted)
                {
                    if (setup.Tokens.Contains(token.Token) || (additionalProvisions.Contains(token.Token)))
                    {
                        return false;
                    }
                }
                else
                {
                    if ((setup.Tokens.Contains(token.Token) == false) && (additionalProvisions.Contains(token.Token) == false))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public bool IsSupported(TargetOS os, OsIoAdapter osIo)
        {
            if (m_TargetOses == null)
            {
                return true;
            }

            foreach (var env in m_TargetOses)
            {
                // Check OS
                if (env.OS.HasValue && env.OS.Value != os)
                {
                    continue;
                }

                // Check adapter
                if (env.IoAdapter.HasValue && env.IoAdapter.Value != osIo)
                {
                    continue;
                }

                return true;
            }

            // No match found
            return false;
        }

        public string? Label => Method.GetCustomAttribute<TestCaseAttribute>()!.Label;

        public override string ToString()
        {
            return $"{FullPath}{Environment.NewLine}\t{string.Join($"{Environment.NewLine}\t", m_Tokens)}";
        }
    }

    public enum VolumeIoAdapter
    {
        Unknown = 0,
        None = Unknown,
        VV,
        FUSE
    }

    /// <summary>
    /// Type of the underlying content source.
    /// </summary>
    public enum ContentSource
    {
        /// <summary>
        /// Content comes from actual physical file system.
        /// </summary>
        PhysicalFileSystem,
        /// <summary>
        /// Content comes from virtual volume (and then possibly routed through specific IO wrapper).
        /// </summary>
        VV,
        Unknown
    }

    [Flags]
    public enum TargetOS
    {
        None = 0,
        Windows = 1,
        Linux = 2,
        Any = Windows | Linux,
    }

    /// <summary>
    /// Defines how the IO is being done.
    /// </summary>
    public enum OsIoAdapter
    {
        None = 0,
        /// <summary>
        /// IO is performed using direct OS-specific APIs (WinAPI, POSIX, ...).
        /// </summary>
        Native,
        /// <summary>
        /// IO is performed using common dotnet API.
        /// </summary>
        DotNet
    }

    public class TestSetupMetadata
    {
        public MethodInfo Method { get; init; }

        public string FullName => $"{Method.ReflectedType!.FullName}.{Method.Name}";
        public bool Valid => (Method.IsPublic && Method.IsStatic);

        public VolumeIoAdapter Platform => AnalyzePlatform();

        private VolumeIoAdapter AnalyzePlatform()
        {
            if (Method.ReturnType.FullName!.Contains("ntfsfilesystemwrapper", StringComparison.OrdinalIgnoreCase))
            {
                return VolumeIoAdapter.None;
            }
            else if (Method.ReturnType.FullName.Contains("fuse_vvfilesystemwrapper", StringComparison.OrdinalIgnoreCase))
            {
                return VolumeIoAdapter.FUSE;
            }
            else if (Method.ReturnType.FullName.Contains("vvfilesystemwrapper", StringComparison.OrdinalIgnoreCase))
            {
                return VolumeIoAdapter.VV;
            }
            else
            {
                return VolumeIoAdapter.Unknown;
            }
        }

        public TestSetupMetadata(MethodInfo method)
        {
            Method = method;

            m_Tokens = method.GetCustomAttributes<SetupProvisionAttribute>().Select(a => a.RequirementToken).ToList();


        }

        protected readonly List<string> m_Tokens;

        public IReadOnlyCollection<string> Tokens => m_Tokens;

        public string? PlatformTag => Method.GetCustomAttribute<TestSetupAttribute>()!.PlatformTag;
        public bool Unique => Method.GetCustomAttribute<TestSetupAttribute>()!.Unique;
        public bool ExplicitTestsOnly => Method.GetCustomAttribute<TestSetupAttribute>()!.ExplicitTestsOnly;

        public ContentSource ContentPlatform => Method.GetCustomAttribute<TestSetupAttribute>()!.ContentPlatform;
        public TargetOS OS => Method.GetCustomAttribute<TestSetupAttribute>()!.OS;

        public override string ToString()
        {
            return $"{Method.ReflectedType!.FullName}.{Method.Name}{Environment.NewLine}\t{string.Join($"{Environment.NewLine}\t", m_Tokens)}";
        }
    }
    public class TestCustomizationBase
    {
        public virtual void OnSetup(IFileSystemWrapper fileSystem)
        {
        }
        public virtual void OnTearDown(IFileSystemWrapper fileSystem)
        {
        }
    }

    public sealed class TestMonitoringScope : IDisposable
    {
        private readonly bool m_AssertOnAnyException;

        public TestMonitoringScope(bool assertOnAnyException = true)
        {
            m_AssertOnAnyException = assertOnAnyException;

            System.AppDomain.CurrentDomain.FirstChanceException += CurrentDomain_FirstChanceException;
        }

        private void CurrentDomain_FirstChanceException(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
        {
            if (m_AssertOnAnyException)
            {
#warning TODO: This does not work (aborts the test rather than failing it). I should be raising some sort of "error level" somewhere instead, and assert on it
                //Debug.Assert(false, $"Exception seen: {e.Exception.Message}");
            }
        }

        private bool m_DisposedValue;

        private void Dispose(bool disposing)
        {
            if (!m_DisposedValue)
            {
                if (disposing)
                {
                    System.AppDomain.CurrentDomain.FirstChanceException -= CurrentDomain_FirstChanceException;
                }

                m_DisposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }

    public static class Constants
    {
        public const string LocalP4Server = "localhost:20251";
        public const string LocalP4User = "vv-test";
    }
}