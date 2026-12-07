using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Serilog;

using System.Reflection;

using WW.VV.Content.Perforce.Proxies.MetadataProxy.Services;

namespace WW.VV.Content.Perforce.Proxies.MetadataProxy
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            PInvoke.PreInitialize();

            await CreateHostBuilder(args).Build().RunAsync();
            await Log.CloseAndFlushAsync();
        }

        public static IHostBuilder CreateHostBuilder(string[] args)
        {
            IHostBuilder builder = Host.CreateDefaultBuilder(args)
                .ConfigureHostConfiguration(configHost =>
                {
                    string env = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";

                    configHost.Sources.Clear();

                    configHost.SetBasePath(Path.GetDirectoryName(Assembly.GetEntryAssembly().Location));
                    configHost.AddJsonFile("appsettings.json");
                    configHost.AddJsonFile($"appsettings.{env}.json", optional: true);
                    configHost.AddEnvironmentVariables();

                    configHost.AddCommandLine(args);
                })
                .ConfigureAppConfiguration((hostContext, configApp) =>
                {
                    string env = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";

                    configApp.SetBasePath(Path.GetDirectoryName(Assembly.GetEntryAssembly().Location));
                    configApp.AddJsonFile("appsettings.json");
                    configApp.AddJsonFile($"appsettings.{env}.json", optional: true);
                    configApp.AddEnvironmentVariables();

                    configApp.AddCommandLine(args);
                })
                .ConfigureServices((hostContext, services) =>
                {
                    // Note: Only consider hosted service for stuff which is "more than transient"
                    services.AddOptions<ProxySettings>().Configure(options => hostContext.Configuration.GetSection("Proxy").Bind(options));

                    services.AddSingleton<TickerService>();
                    services.AddSingleton<FileMetadataService>();
                    services.AddSingleton<WorkspaceService>();

                    services.AddWindowsService();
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
                    webBuilder.UseStartup<Startup>();
                });

            return builder;
        }
    }
}
