using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using Serilog;

using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.Json;
using WW.VV.Hosting.Server.Services;
using WW.VV.Content.Perforce.Api.Managed;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using WW.VV.Hosting.Server.Support;
using WW.VV.Hosting.Server.Services.VolumeManagement;
using System.CommandLine;
using WW.VV.Core.Services;
using System.Diagnostics;

namespace WW.VV.Hosting.Server
{
    public partial class Program
    {
        private static bool s_ServiceMode = true;

        private static string GetBasePath()
        {
            Assembly? entryAssembly = Assembly.GetEntryAssembly();

            Debug.Assert(entryAssembly != null, "Entry assembly cannot be null");

            string? basePath = Path.GetDirectoryName(entryAssembly.Location);

            Debug.Assert(basePath != null, "Base path cannot be null");

            return basePath;
        }

        public static IHostBuilder CreateHostBuilder(string[] args)
        {
            string basePath = GetBasePath();

            IHostBuilder builder = Host.CreateDefaultBuilder(args)
                .ConfigureHostConfiguration(configHost =>
                {
                    string env = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";

                    configHost.Sources.Clear();

                    configHost.SetBasePath(basePath);
                    configHost.AddJsonFile("appsettings.json");
                    configHost.AddJsonFile($"appsettings.{env}.json", optional: true);
                    configHost.AddEnvironmentVariables();

                    configHost.AddCommandLine(args);
                })
                .ConfigureAppConfiguration((hostContext, configApp) =>
                {
                    string env = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";

                    configApp.SetBasePath(basePath);
                    configApp.AddJsonFile("appsettings.json");
                    configApp.AddJsonFile($"appsettings.{env}.json", optional: true);
                    configApp.AddEnvironmentVariables();

                    configApp.AddCommandLine(args);
                })
                .ConfigureServices((hostContext, services) =>
                {
                    // Note: Only consider hosted service for stuff which is "more than transient"
                    services.AddOptions<ServerSettings>().Configure(options => hostContext.Configuration.GetSection("VV.Server").Bind(options));
                    services.AddSingleton<TickerService>();
                    services.AddSingleton<CacheService>();
                    services.AddSingleton<ImageCacheService>();
                    // services.AddHostedService(provider => provider.GetRequiredService<TickerService>());
                    services.AddSingleton<Service>();
                    services.AddSingleton<IVolumeManagerService>(provider => provider.GetRequiredService<Service>());
                    services.AddHostedService(provider => provider.GetRequiredService<Service>());

                    services.AddSingleton<PluginService>();
                    //services.AddSingleton<IVolumeManagerService>(provider => provider.GetRequiredService<PluginService>());
                    services.AddHostedService(provider => provider.GetRequiredService<PluginService>());

                    if (s_ServiceMode)
                    {
                        services.AddWindowsService();
                    }
                })
                .ConfigureLogging((hostContext, logging) =>
                {
                    logging.ClearProviders();
                    logging.AddConsole();
                    logging.AddDebug();

                    var logger = new LoggerConfiguration()
                        .Enrich.FromLogContext()
                        .ReadFrom.Configuration(hostContext.Configuration)
                        .CreateLogger();

                    logging.AddConfiguration(hostContext.Configuration);
                    logging.AddSerilog(logger);
                })
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder
                        .UseStartup<Startup>();
                });

            if (s_ServiceMode == false)
            {
                builder.UseConsoleLifetime();
            }

            return builder;
        }
        public static async Task Main(string[] args)
        {
            PInvoke.StaticInitialize();

            // Not needed, things work in console mode as well.
            // await DetectServiceModeAsync(args);

            await CreateHostBuilder(args).Build().RunAsync();
            await Log.CloseAndFlushAsync();
        }

        private static async Task DetectServiceModeAsync(string[] args)
        {
            var serviceMode = new Option<bool>(name: "--serviceMode", description: "If set the app runs in service mode (lifetime etc.).");

            serviceMode.AddAlias("--service");
            serviceMode.AddAlias("-sm");

            var rootCommand = new RootCommand();

            rootCommand.AddOption(serviceMode);
            rootCommand.SetHandler((serviceMode) =>
            {
                s_ServiceMode = serviceMode;
            },
                serviceMode);

            await rootCommand.InvokeAsync(args);
        }
    }
}
