using System;
using InterviewBackend.Infra.Configuration;
using InterviewBackend.Infra.Diagnostics.Logging;

namespace InterviewBackend.Infra.AspNet.Bootstrap;

/// <summary>
/// Handles pre-builder environment initialization, configuration loading, and logging bootstrap.
/// </summary>
public static class MicroserviceBootstrap
{
    /// <summary>
    /// Initializes application-level environment settings, AppSettings configuration, and Serilog.
    /// </summary>
    /// <param name="applicationName">The distinct name of the application.</param>
    public static void Init(string applicationName = "InterviewBackend")
    {
        // 1. Fix Linux container inotify limits on cloud container hosts (Render, Docker)
        Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "1");
        Environment.SetEnvironmentVariable("APPLICATION_NAME", applicationName);

        // 2. Load static AppSettings configuration
        AppSettings.Init();

        // 3. Configure Serilog logging
        NijexLogger.Configure(applicationName);
    }
}
