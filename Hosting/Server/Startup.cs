using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using WW.VV.Hosting.Server.Support;

namespace WW.VV.Hosting.Server
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        public void ConfigureServices(IServiceCollection services)
        {
#warning TODO: Is this static?!? I need it dynamic for plugins!!
            services.AddControllers();
            //    .AddJsonOptions((options) => 
            //{
            //    options.JsonSerializerOptions.TypeInfoResolver = JsonDeserializationHelpers.GetJsonTypeResolver();
            //});
            //services.AddSingleton<DynamicJsonTypeResolver>();
            // services.AddSingleton<IConfigureOptions<JsonOptions>, ConfigureJsonOptions>();
            services.AddTransient<IConfigureOptions<JsonOptions>, ConfigureJsonOptions>();

            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen();
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            // if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseRouting();
            app.UseAuthorization();
            app.UseMiddleware<Common.Support.RequestLoggingMiddleware>();

            app.UseEndpoints((IEndpointRouteBuilder builder) =>
            {
                builder.MapControllers();
            });
        }
    }
}
