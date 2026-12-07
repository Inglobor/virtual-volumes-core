using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

using System.Text;

namespace WW.VV.Hosting.Common.Support
{
    public class RequestLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;

        public RequestLoggingMiddleware(
        RequestDelegate next,
        ILogger<RequestLoggingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task Invoke(HttpContext context)
        {
            var injectedRequestStream = new MemoryStream();

            try
            {
                var requestLog =
                $"REQUEST HttpMethod: {context.Request.Method}, Path: {context.Request.Path}";

                using (var bodyReader = new StreamReader(context.Request.Body))
                {
                    var bodyAsText = await bodyReader.ReadToEndAsync();
                    if (string.IsNullOrWhiteSpace(bodyAsText) == false)
                    {
                        requestLog += $", Body : {bodyAsText}";
                    }

                    var bytesToWrite = Encoding.UTF8.GetBytes(bodyAsText);

                    await injectedRequestStream.WriteAsync(bytesToWrite, 0, bytesToWrite.Length);

                    injectedRequestStream.Seek(0, SeekOrigin.Begin);
                    context.Request.Body = injectedRequestStream;
                }

                _logger.LogInformation(requestLog);

                await _next.Invoke(context);
            }
            finally
            {
                await injectedRequestStream.DisposeAsync();
            }
        }

        //public void Configure(
        //IApplicationBuilder app,
        //IHostingEnvironment env,
        //ILoggerFactory loggerFactory)
        //{
        //    loggerFactory.AddConsole(Configuration.GetSection("Logging"));
        //    loggerFactory.AddDebug(LogLevel.Trace);

        //    app.UseMiddleware();
        //    app.UseMvc();
        //}
    }
}
