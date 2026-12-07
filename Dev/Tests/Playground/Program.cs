using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Serilog;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Adapters.Common;
using WW.VV.Adapters.Remote;
using WW.VV.Api;
using WW.VV.Api.Configuration;
using WW.VV.Api.Factories;
using WW.VV.Api.InProc;
using WW.VV.Api.Server;
using WW.VV.Common;
using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.Helpers;
using WW.VV.Tests.Common;
using WW.VV.Wrappers.VV;

namespace WW.VV.Tests.Playgound
{
    [TestClass]
    public static partial class EntryPoint
    {
        public const string P4ServerUrl = Constants.LocalP4Server;
        public static string TargetPlatform = "win";
        // public static string TargetPlatform = "linux";

        [TestMethod]
        public static async Task Main(string[] _)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                TargetPlatform = "win";
            }
            else
            {
                TargetPlatform = "linux";
            }

            // TestCaseBase.EnableLogging();

            Console.WriteLine("Playground: Starting...");

            // Test_Nuc();
            // Test_Eve();
            // Test_Empty();

            // Test_Aux();
        }

        private static void Test_Aux()
        {
            // ServerHttpInteropAdapter.GetVolumeForTag(null, new("dummy"), "guid", Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

            IServerVolumeBuilder builder = ServerVolumeBuilder.CreateBuilder();

            // builder.WithLogger(logger);
            builder.WithHost(new("http://localhost:13315"));

            var volume = builder.TryGetVolumeForTag("{B01ACFAB-D3D8-41C0-86D1-7C49AA4F5A20}$$workspace", null);

            return;
        }

        private static void Test_Nuc()
        {
            ILoggerFactory loggerFactory = CreateDefaultLoggerFactory();
            Microsoft.Extensions.Logging.ILogger logger = loggerFactory.CreateLogger("Logger");

            //Console.WriteLine("Press a key (1)!");
            //Console.ReadLine();

            using FirstChanceExceptionLogger exceptionLogger = new(logger);
            using ILowLevelContentServer contentServer = CreateContentServer_Nuc(logger);
            using IDirectoryCache directoryCache = new DirectoryCache(GetTmxyCsPath(), logger);

            using IDisposable volume = CreateVolume_Nuc(logger, contentServer, directoryCache);

            //Console.WriteLine("Press a key to test!");

            //Console.ReadLine();

            // ServerHttpInteropAdapter.GetVolumeForTag(null, new Uri("http://localhost:13315"), "abcdef", Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

            Console.WriteLine("Press a key to quit!");
            Console.ReadLine();
            Console.WriteLine("Disposing adapter..");
        }

        private static ILoggerFactory CreateDefaultLoggerFactory()
        {
            return LoggerFactory.Create(builder =>
            {
                // var logger = new Serilog.LoggerConfiguration().MinimumLevel.Verbose().WriteTo.File(GetLogFilePath()).WriteTo.Console(Serilog.Events.LogEventLevel.Verbose).CreateLogger();
                var logger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.File(GetLogFilePath(), rollingInterval: RollingInterval.Day, rollOnFileSizeLimit: true).WriteTo.Console(Serilog.Events.LogEventLevel.Verbose).CreateLogger();

                builder.AddSerilog(logger, true);
            });
        }

        private static string GetLogFilePath()
        {
            Console.WriteLine("Getting log file path!");

            if (TargetPlatform == "win")
            {
                return "c:\\tmxz\\logs\\play\\log-";
            }
            else
            {
                return "/opt/tmxy/logs/play/log-";
            }
        }

        private static IDisposable CreateVolume_Nuc(Microsoft.Extensions.Logging.ILogger logger, ILowLevelContentServer contentServer, IDirectoryCache directoryCache)
        {
            bool useLocalVolume = false;
            
            useLocalVolume = true;

            IVolumeBuilder builder;

            if (useLocalVolume)
            {
                var builder0 = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder();

                builder = builder0;

                string effectiveStoreRoot = @"c:\tmxz\p4ic";
                var p4ImageCache = UnbufferedDiskContentCache2.Deserialize(effectiveStoreRoot) ?? UnbufferedDiskContentCache2.CreateNew(effectiveStoreRoot);

                builder0
                    .UseContentServer(contentServer)
                    .UseDirectoryCache(directoryCache)
                    .WithLocalStore(WW.VV.Core.Stores.Factory.GetOnDemandStore(GetTmxyStorePath(), null, false))
                    .WithCacheBlockCount(128 * 1024)
                    .UseP4ImageCache(p4ImageCache);
            }
            else
            {
                var builder1 = WW.VV.Api.Server.ServerVolumeBuilder.CreateBuilder();

                builder = builder1;

                builder1.ConfigureLifetime((config) =>
                    config.WithTransientLifetime(TimeSpan.FromMinutes(5))
                );

                builder1.WithHost(new Uri("http://localhost:13315"));
                builder1.WithClientTag("abcdef");
                builder1.WithP4ImageCache(true);
            }

            SetUpCommonConfigurationForNucVolume(logger, builder);

            return builder.Build();
        }

        private static void SetUpCommonConfigurationForNucVolume(Microsoft.Extensions.Logging.ILogger logger, IVolumeBuilder builder)
        {
            builder
            .WithMountPath(GetTmxyMountPath())
            .WithEmptyLocalLayer()
            .WithP4Credentials(P4ServerUrl, "vv-test", "")
            .WithPerforceShelveLayerFromStream("shelve", null, "//ue/ops_test", 15, @"c:\tmxz\p4shltmp")
            //.WithPerforceMirrorLayerFromStream("ue-main", null, "//ue/ops_test", 100)
            .WithLogger(logger)
            .WithStorageRoot(GetTmxyStorePath())
            .WithStorageSettings(createAlways: false);

            // WW.VV.Layers.Perforce.Workspace.IVolumeBuilderExtensions.WithPerforceWorkspaceLayer(builder, new() { ServerAddress = P4ServerUrl, User = "vv-test" }, "vv-test_ue_ops", "test", storeRoot: @"c:\tmxz\p4wstmp", proxyUrl: "http://localhost:5134");

            builder
                .UseStreamAtChangeListContentSource(P4ServerUrl, "vv-test", "//ue/ops", 100)
                //.UseStreamSizesAtChangeListContentSource(P4ServerUrl, "vv-test", "//ue/ops", 100)
                //.UseStreamKeysAtChangeListContentSource(P4ServerUrl, "vv-test", "//ue/ops_test", 100, "http://localhost:5134")
                // TODO...
                .UseContentRoot(GetTmxyCsPath())
                .UseRequireCachedContent(false)
                .WithServerInformationSource(P4ServerUrl, "vv-test")
                // .WitMetaDataProxyInformationSource(P4ServerUrl, new("http://localhost:5134"))
                .UseAllowDeserialize(true);
        }

        private static ILowLevelContentServer CreateContentServer_Nuc(Microsoft.Extensions.Logging.ILogger logger)
        {
            string effectiveStoreRoot = Path.Combine(GetTmxyCsPath(), "p4ic");
            var p4ImageCache = UnbufferedDiskContentCache2.Deserialize(effectiveStoreRoot) ?? UnbufferedDiskContentCache2.CreateNew(effectiveStoreRoot);

            return new ContentServerBuilder()
                .UseContentRoot(GetTmxyCsPath())
                .UseRequireCachedContent(false)
                .UseAllowNodeQueries(true)
                .UseAllowDeserialize(true)
                .UseLogger(logger)
                .UseP4ImageCache(p4ImageCache)
                .Build();
        }

        // static bool s_Loop = true;
        static bool s_Loop = true;
        static int s_LoopCnt = 100;

        private static string GetTmxyMountPath()
        {
            if (TargetPlatform == "win")
            {
                // return "c:\\tmxz\\mnt";
                return @"W:";
            }
            else
            {
                return "/opt/tmxy/mnt";
            }
        }

        private static string GetTmxyStorePath()
        {
            if (TargetPlatform == "win")
            {
                return "c:\\tmxz\\store";
            }
            else
            {
                return "/opt/tmxy/store";
            }
        }
        private static string GetTmxyShelveStorePath()
        {
            if (TargetPlatform == "win")
            {
                return "c:\\tmxz\\store-shelve";
            }
            else
            {
                return "/opt/tmxy/store-shelve";
            }
        }

        private static string GetTmxyRootPath()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                return $"c:\\tmxz";
            }
            else
            {
                return $"/opt/tmxy";
            }
        }

        private static string GetTmxyCsPath()
        {
            if (TargetPlatform == "win")
            {
                return $"c:\\tmxz\\cs";
            }
            else
            {
                return $"/opt/tmxy/cs";
            }
        }

        private static void Test_Empty()
        {
            ILoggerFactory loggerFactory = CreateDefaultLoggerFactory();
            Microsoft.Extensions.Logging.ILogger logger = loggerFactory.CreateLogger("Logger");

            using FirstChanceExceptionLogger exceptionLogger = new(logger);
            using IDisposable volume = CreateVolume_Empty(logger);

            Console.WriteLine("Press a key (2)!");

            // while (s_Loop)
            // while (s_LoopCnt-- > 0)
            {
                Thread.Sleep(1000);
                // Console.WriteLine($"Loop cnt: {s_LoopCnt}");
            }

            Console.ReadLine();
            Console.WriteLine("Disposing adapter..");
        }
        private static IDisposable CreateVolume_Empty(Microsoft.Extensions.Logging.ILogger logger)
        {

            IVolumeBuilder builder;
            bool useLocalVolume = false;

            useLocalVolume = true;

            if (useLocalVolume)
            {
                var builder0 = InProcVolumeBuilder.CreateBuilder();

                builder0
                    .WithLocalStore(WW.VV.Core.Stores.Factory.GetOnDemandStore(GetTmxyStorePath(), null, false))
                    .WithCacheBlockCount(128 * 1024);

                builder = builder0;
            }
            else
            {
                var builder0 = WW.VV.Api.Server.ServerVolumeBuilder.CreateBuilder();

                builder0.ConfigureLifetime((config) =>
                    config.WithTransientLifetime(TimeSpan.FromMinutes(5))
                );
                builder0.WithHost(new Uri("http://localhost:13315"));

                builder = builder0;
            }

            builder
            .WithMountPath(GetTmxyMountPath())
            .WithEmptyLocalLayer()
            .WithLogger(logger)
            .WithDbgKeepFrameContent()
            .WithStoreFrameDuration(TimeSpan.FromSeconds(10));
            // .WithFuseAdapter();

            builder.WithStorageRoot(GetTmxyStorePath());
            builder.WithStorageSettings(createAlways: false);

            return builder
                .Build();
        }
    }
}
