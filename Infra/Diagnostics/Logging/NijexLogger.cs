using System;
using Serilog;
using Serilog.Events;

namespace InterviewBackend.Infra.Diagnostics.Logging;

/// <summary>
/// Configures structured logging for the application.
/// </summary>
public static class NijexLogger
{
    /// <summary>
    /// Configures Serilog with structured console output and log filtering.
    /// </summary>
    public static void Configure(string applicationName)
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", applicationName)
            .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] ({Application}) {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }
}
