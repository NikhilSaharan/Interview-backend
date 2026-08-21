using System;
using System.Reflection;
using FluentValidation;
using InterviewBackend.Infra.AspNet.Filters;
using InterviewBackend.Infra.AspNet.Middlewares;
using InterviewBackend.Infra.Integrations.Gemini;
using Mapster;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace InterviewBackend.Infra.AspNet.Bootstrap;

/// <summary>
/// Options for configuring standard application defaults.
/// </summary>
public class MicroserviceOptions
{
    /// <summary>
    /// Port number to bind for HTTP hosting.
    /// </summary>
    public int port { get; set; } = 5059;
}

/// <summary>
/// Extension methods for registering and applying standard infrastructure pipeline defaults.
/// </summary>
public static class MicroserviceDefaultsExtensions
{
    /// <summary>
    /// Configures standard logging, controllers, filters, JSON options, Mapster, and FluentValidation.
    /// </summary>
    public static WebApplicationBuilder AddMicroserviceDefaults(this WebApplicationBuilder builder, MicroserviceOptions options)
    {
        // 1. Serilog Integration
        builder.Host.UseSerilog();

        // 2. Port Binding (Supports dynamic cloud PORT environment variables)
        int host_port = int.TryParse(Environment.GetEnvironmentVariable("PORT"), out var p) ? p : options.port;
        builder.WebHost.UseUrls($"http://*:{host_port}");

        // 3. Configure Large Payload support for Base64 screenshots
        builder.Services.Configure<FormOptions>(form_opts =>
        {
            form_opts.ValueLengthLimit = int.MaxValue;
            form_opts.MultipartBodyLengthLimit = 50 * 1024 * 1024; // 50MB
        });

        // 4. Register FluentValidation with auto-assembly scanning
        var entry_assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        builder.Services.AddValidatorsFromAssembly(entry_assembly);

        // 5. Register Mapster auto-mapping scanning
        TypeAdapterConfig.GlobalSettings.Scan(entry_assembly);

        // 6. Register GeminiVisionClient with HttpClient
        builder.Services.AddHttpClient<GeminiVisionClient>(client =>
        {
            client.Timeout = TimeSpan.FromMinutes(3);
        });

        // 7. Register CORS Policy
        builder.Services.AddCors(cors_opts =>
        {
            cors_opts.AddPolicy("AllowAll", policy =>
            {
                policy.SetIsOriginAllowed(_ => true)
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials();
            });
        });

        // 8. Register MVC Controllers with global SanitizeAndValidateDtoFilter
        builder.Services.AddControllers(ctrl_opts =>
        {
            ctrl_opts.Filters.Add<SanitizeAndValidateDtoFilter>();
        });

        builder.Services.AddOpenApi();

        return builder;
    }

    /// <summary>
    /// Applies standard middleware pipeline in exact enterprise order.
    /// </summary>
    public static WebApplication UseMicroserviceDefaults(this WebApplication app)
    {
        // 1. Global Exception Handling Middleware
        app.UseMiddleware<ExceptionHandlingMiddleware>();

        // 2. Development OpenApi / Swagger
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        // 3. CORS
        app.UseCors("AllowAll");

        // 4. Routing & Controllers
        app.MapControllers();

        return app;
    }
}
