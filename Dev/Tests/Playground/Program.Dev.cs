using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Serilog;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using WW.VV.Api;
using WW.VV.Api.Factories;
using WW.VV.Api.InProc;
using WW.VV.Common;
using WW.VV.Common.Cache2;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Core;
using WW.VV.Core.Helpers;
using WW.VV.Layers.Perforce.Workspace;
using WW.VV.Tests.Common;
using WW.VV.Wrappers.VV;

namespace WW.VV.Tests.Playgound
{
    public static partial class EntryPoint
    {
        private static void Test_0()
        {
            ILoggerFactory loggerFactory = CreateDefaultLoggerFactory();
            Microsoft.Extensions.Logging.ILogger logger = loggerFactory.CreateLogger("Logger");

            using FirstChanceExceptionLogger exceptionLogger = new(logger);
            using ILowLevelContentServer contentServer = CreateContentServer_0(logger);
            using IDirectoryCache directoryCache = new DirectoryCache(GetTmxyCsPath(), logger);

            using IDisposable volume = CreateVolume_0(logger, contentServer, directoryCache);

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

        private static ILowLevelContentServer CreateContentServer_0(Microsoft.Extensions.Logging.ILogger logger)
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

        private static IDisposable CreateVolume_0(Microsoft.Extensions.Logging.ILogger logger, ILowLevelContentServer contentServer, IDirectoryCache directoryCache)
        {
            bool useLocalVolume = false;
            IVolumeBuilder builder;

            if (useLocalVolume)
            {
                var builder0 = WW.VV.Api.InProc.InProcVolumeBuilder.CreateBuilder();

                builder = builder0;

                builder0
                .UseContentServer(contentServer)
                .UseDirectoryCache(directoryCache)
                .WithLocalStore(WW.VV.Core.Stores.Factory.GetOnDemandStore(GetTmxyStorePath(), null, false))
                .WithCacheBlockCount(128 * 1024);

                string effectiveStoreRoot = @"c:\tmxz\p4ic";
                var p4ImageCache = UnbufferedDiskContentCache2.Deserialize(effectiveStoreRoot) ?? UnbufferedDiskContentCache2.CreateNew(effectiveStoreRoot);

                builder0
                    .UseP4ImageCache(p4ImageCache)
                    .UseP4ImageCachePath(effectiveStoreRoot);
            }
            else
            {
                var builder1 = WW.VV.Api.Server.ServerVolumeBuilder.CreateBuilder();

                builder = builder1;

                builder1.ConfigureLifetime((config) =>
                    config.WithTransientLifetime(TimeSpan.FromMinutes(5))
                );

                builder1.WithClientTag("workspace test");
                builder1.WithHost(new Uri("http://localhost:13315"));

                builder1.WithP4ImageCache(true);
            }

            SetUpCommonConfigurationForSampleVolume(logger, builder);

            return builder.Build();
        }
        private static void SetUpCommonConfigurationForSampleVolume(Microsoft.Extensions.Logging.ILogger logger, IVolumeBuilder builder)
        {
            builder
            .WithMountPath(GetTmxyMountPath())
            .WithEmptyLocalLayer()
            .WithP4Credentials("server:1666", "user", "")
            .WithLogger(logger)
            .WithStorageRoot(GetTmxyStorePath())
            .WithStorageSettings(createAlways: false);

            WW.VV.Layers.Perforce.Workspace.IVolumeBuilderExtensions.WithPerforceWorkspaceLayer(builder, new("server:1666", "user", null), "workspace", "test", storeRoot: @"c:\tmxz\p4wstmp", proxyUrl: "http://localhost:5134");
            // WW.VV.Layers.Perforce.Workspace.IVolumeBuilderExtensions.WithPerforceWorkspaceContentSource(builder, "server:1666", "user", "workspace");

            builder
                // .UseSubTreeAtChangeListContentSource(P4ServerUrl, "vv-test", "//ue/ops", 100)
                // .UseStreamSizesAtChangeListContentSource(P4ServerUrl, "vv-test", "//ue/ops", 100)
                // .UseStreamKeysAtChangeListContentSource(P4ServerUrl, "vv-test", "//ue/ops_test", 100, "http://localhost:5134")
                // TODO...
                .UseContentRoot(GetTmxyCsPath())
                .UseRequireCachedContent(false)
                .WithServerInformationSource("server:1666", "user")
                .WitMetaDataProxyInformationSource("server:1666", new("http://localhost:5134"))
                .UseAllowDeserialize(true);
        }
    }
}
