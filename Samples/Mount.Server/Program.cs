using Microsoft.Extensions.Logging;

using Serilog;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Api.Configuration;
using WW.VV.Api.Factories;
using WW.VV.Api.Server;
using WW.VV.Common;
using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Layers.Filter;

using WW.VV.Adapters.WinFSP.API;

namespace WW.VV.Tools.Mount.Server
{
    public static partial class EntryPoint
    {
        public const string P4ServerUrl = "localhost:20251";
        private static string TargetPlatform = "win";
        // public static string TargetPlatform = "linux";

        public static int Main(string[] _)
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

            TestFUSEBasics_Nuc();

            return 0;
        }

        private static void TestFUSEBasics_Nuc()
        {
            ILoggerFactory loggerFactory = CreateDefaultLoggerFactory();
            Microsoft.Extensions.Logging.ILogger logger = loggerFactory.CreateLogger("Logger");

            using FirstChanceExceptionLogger exceptionLogger = new(logger);

            using IDisposable volume = CreateVolume_Nuc(logger);

            Console.WriteLine("Press a key!");
            Console.ReadLine();

            Console.WriteLine("Disposing adapter..");
        }

        private static ILoggerFactory CreateDefaultLoggerFactory()
        {
            return LoggerFactory.Create(builder =>
            {
                // var logger = new Serilog.LoggerConfiguration().MinimumLevel.Verbose().WriteTo.File(GetLogFilePath()).WriteTo.Console(Serilog.Events.LogEventLevel.Verbose).CreateLogger();
                var logger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.File(GetLogFilePath(), rollingInterval: RollingInterval.Day, rollOnFileSizeLimit: true).WriteTo.Console(Serilog.Events.LogEventLevel.Information).CreateLogger();

                builder.AddSerilog(logger, true);
            });
        }

        private static string GetLogFilePath()
        {
            if (TargetPlatform == "win")
            {
                return "c:\\tmxz\\logs\\play\\log-";
            }
            else
            {
                return "/opt/tmxy/logs/play/log-";
            }
        }

        private static IDisposable CreateVolume_Nuc(Microsoft.Extensions.Logging.ILogger logger)
        {
            IServerVolumeBuilder builder = WW.VV.Api.Server.ServerVolumeBuilder.CreateBuilder();

            builder
            .WithMountPath(GetTmxyMountPath())
            .WithEmptyLocalLayer()
            .WithP4Credentials(P4ServerUrl, "vv-test", "")
            .WithPerforceMirrorLayerFromStream("ue-main", null, "//ue/ops", 100)
            .WithLogger(logger)
            .WithStorageRoot(GetTmxyStorePath());

            builder.ConfigureLifetime((config) =>
                config.WithTransientLifetime(TimeSpan.FromMinutes(5))
            );

            builder
                .UseSubTreeAtChangeListContentSource(P4ServerUrl, "vv-test", "//ue/ops", 100)
                 .UseStreamSizesAtChangeListContentSource(P4ServerUrl, "vv-test", "//ue/ops", 100)
                 .UseStreamKeysAtChangeListContentSource(P4ServerUrl, "vv-test", "//ue/ops_test", 100, "http://localhost:5134")
                // TODO...
                .UseContentRoot(GetTmxyCsPath())
                .UseRequireCachedContent(false)
                .WithServerInformationSource(P4ServerUrl, "vv-test")
                .WitMetaDataProxyInformationSource(P4ServerUrl, new("http://localhost:5134"))
                .UseAllowDeserialize(true);

            DirectoryConfiguration filter = new();

            filter.Exclude("/Engine/Source/Test");
            filter.Exclude("/Engine/Sources/Test1");
            filter.Exclude("/Engine/Sources/Test3");
            filter.Exclude("/Sources");
            builder.WithFilterLayer("filter", filter);
            builder.UseWinFSPAdapter();

            builder.WithHost(new Uri("http://localhost:13315"));

            return builder.Build();
        }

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
    }
}
