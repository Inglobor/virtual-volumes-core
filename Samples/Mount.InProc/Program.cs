using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Serilog;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Api.Configuration;
using WW.VV.Api.Factories;
using WW.VV.Api.InProc;
using WW.VV.Common;
using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.Helpers;
using WW.VV.Wrappers.VV;
using WW.VV.Layers.Filter;

namespace WW.VV.Tools.Mount.InProc
{
    public static partial class EntryPoint
    {
        public const string P4ServerUrl = "localhost:20251";
        private static string TargetPlatform = "win";
        // public static string TargetPlatform = "linux";

        [TestMethod]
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
            using ILowLevelContentServer contentServer = CreateContentServer_Nuc(logger);
            using IDirectoryCache directoryCache = new DirectoryCache(GetTmxyCsPath(), logger);

            using IDisposable volume = CreateVolume_Nuc(logger, contentServer, directoryCache);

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

        private static IDisposable CreateVolume_Nuc(Microsoft.Extensions.Logging.ILogger logger, ILowLevelContentServer contentServer, IDirectoryCache directoryCache)
        {
            IInProcVolumeBuilder builder = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder();

            builder
            .WithMountPath(GetTmxyMountPath())
            .WithEmptyLocalLayer()
            .WithP4Credentials(P4ServerUrl, "vv-test", "")
            .WithPerforceMirrorLayerFromStream("ue-main", null, "//ue/ops", 100)
            .WithFilterLayer("filter", new() { Name = "Engine", Children = [ new DirectoryConfiguration() { Name = "Source", IsExcluded = true } ] })
            .WithLogger(logger)
            .WithStorageRoot(GetTmxyStorePath());

            builder
            .UseContentServer(contentServer)
            .UseDirectoryCache(directoryCache)
            .WithLocalStore(WW.VV.Core.Stores.Factory.GetOnDemandStore(GetTmxyStorePath(), null, false))
            .WithCacheBlockCount(128 * 1024);

            // TODO This is nonsense here, lifetime is driven by app.
            //builder.ConfigureLifetime((config) =>
            //    config.WithTransientLifetime(TimeSpan.FromMinutes(5))
            //);

            string effectiveStoreRoot = @"c:\tmxz\p4ic";
            var p4ImageCache = UnbufferedDiskContentCache2.Deserialize(effectiveStoreRoot) ?? UnbufferedDiskContentCache2.CreateNew(effectiveStoreRoot);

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

            builder
                .UseP4ImageCache(p4ImageCache);

            if (Environment.OSVersion.Platform == PlatformID.Unix)
            {
                builder.WithFuseAdapter();
            }

            return builder.Build();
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
