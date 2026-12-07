using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Serilog;

using System;
using System.Diagnostics;

namespace SerilogTest
{
    internal class Program
    {
        static void Main(string[] _)
        {
            Log.Logger = new LoggerConfiguration().WriteTo.Console().WriteTo.Seq("http://localhost:5341").CreateLogger();
            Log.Information("Hello {name} (seq)", "Kitty Cat");

            var host = Host.CreateDefaultBuilder() // Initialising the Host 
                .ConfigureServices(services => 
                {
                    var serviceProvider = services.BuildServiceProvider();
                    ILogger<PrintTimeService>? logger = serviceProvider.GetService<ILogger<PrintTimeService>>();

                    Debug.Assert(logger != null, "Logger is null");

                    services.AddSingleton<Microsoft.Extensions.Logging.ILogger>(logger);
                    services.AddHostedService<PrintTimeService>();
                })
                .UseSerilog() // Add Serilog
                .Build(); // Build the Host

            host.Start();

            // Why this does not work?
            var logger2 = host.Services.GetService(typeof(Microsoft.Extensions.Logging.ILogger)) as Microsoft.Extensions.Logging.ILogger;
            ILogger<PrintTimeService>? logger = host.Services.GetService<ILogger<PrintTimeService>>();

            Debug.Assert(logger != null);

            logger.LogInformation("Logging initialized (seq, logger 0)");

            var t = new Thread(DummyThreadProc);

            t.Start(logger);

            Console.ReadLine();

            host.Dispose();
        }

        private static void DummyThreadProc(object? obj)
        {
            Microsoft.Extensions.Logging.ILogger? logger = obj as Microsoft.Extensions.Logging.ILogger;

            Debug.Assert(logger != null, "Logger is null");

            while (true)
            {
                logger.LogInformation("This gets to Seq (1)");

                Thread.Sleep(10000);
            }
        }
    }

    public class PrintTimeService(Microsoft.Extensions.Logging.ILogger<PrintTimeService> logger) : BackgroundService
    {
        private readonly Microsoft.Extensions.Logging.ILogger _logger = logger;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
#pragma warning disable CA1873
                _logger.LogInformation("This gets to Seq (2): {CurrentTime}", DateTime.UtcNow);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }

            _logger.LogInformation("Stopping at {CurrentTime}", DateTimeOffset.UtcNow);
#pragma warning restore CA1873
        }
    }
}