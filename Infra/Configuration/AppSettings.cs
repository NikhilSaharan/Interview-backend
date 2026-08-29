using System;
using System.IO;
using System.Text.Json;
using InterviewBackend.Infra.Diagnostics.Errors;
using Microsoft.Extensions.Hosting;

namespace InterviewBackend.Infra.Configuration;

/// <summary>
/// Root strongly-typed application settings model.
/// </summary>
public class AppSettingsModel
{
    /// <summary>
    /// Administrative access and licensing configuration.
    /// </summary>
    public AdminModel admin { get; set; } = new();

    /// <summary>
    /// Google Gemini Vision AI settings.
    /// </summary>
    public required GeminiModel gemini { get; set; }

    /// <summary>
    /// Client desktop application settings.
    /// </summary>
    public ClientModel client { get; set; } = new();
}

/// <summary>
/// Configuration properties for administrative operations and licensing.
/// </summary>
public class AdminModel
{
    /// <summary>
    /// Master administrative PIN for device management and remote access control.
    /// </summary>
    public string master_pin { get; set; } = string.Empty;

    /// <summary>
    /// Cryptographic HMAC salt key used for offline license verification.
    /// </summary>
    public string salt_key { get; set; } = string.Empty;
}

/// <summary>
/// Configuration properties for Gemini AI integration.
/// </summary>
public class GeminiModel
{
    /// <summary>
    /// Gemini API secret key.
    /// </summary>
    public required string api_key { get; set; }

    /// <summary>
    /// Gemini model identifier name.
    /// </summary>
    public string model { get; set; } = "gemini-3.5-flash-lite";
}

/// <summary>
/// Endpoints and URLs for the client application.
/// </summary>
public class ClientModel
{
    /// <summary>
    /// Base URL for administrative device API.
    /// </summary>
    public string backend_url { get; set; } = "https://interview-backend-lr88.onrender.com/admin/devices";

    /// <summary>
    /// Hosted frontend web application URL.
    /// </summary>
    public string frontend_url { get; set; } = "https://interview-frontend-swart.vercel.app/popup.html";
}

/// <summary>
/// Static configuration access class initialized at application startup.
/// </summary>
public static class AppSettings
{
    /// <summary>
    /// Global strongly-typed configuration values.
    /// </summary>
    public static AppSettingsModel values { get; private set; } = null!;

    /// <summary>
    /// Loads and deserializes configuration from environment-specific JSON files and environment variables.
    /// </summary>
    public static void Init()
    {
        string env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? Environments.Development;
        string filename = $"appsettings.{env}.json";

        string settings_file = Path.Combine(AppContext.BaseDirectory, "Infra", "Configuration", filename);
        if (!File.Exists(settings_file))
        {
            settings_file = Path.Combine(AppContext.BaseDirectory, "Infra", "Configuration", "appsettings.json");
        }

        if (!File.Exists(settings_file))
        {
            settings_file = $"Infra/Configuration/{filename}";
            if (!File.Exists(settings_file))
            {
                settings_file = "Infra/Configuration/appsettings.json";
            }
        }

        if (File.Exists(settings_file))
        {
            string json_string = File.ReadAllText(settings_file);
            values = JsonSerializer.Deserialize<AppSettingsModel>(json_string) ?? throw new NijexUnprocessableRequestException("Failed to deserialize appsettings");
        }
        else
        {
            values = new AppSettingsModel
            {
                admin = new AdminModel(),
                gemini = new GeminiModel { api_key = "", model = "gemini-3.5-flash-lite" }
            };
        }

        // Single standard environment variable overrides for Render, Cloud, and Docker
        string? env_pin = Environment.GetEnvironmentVariable("ADMIN_MASTER_PIN");
        if (!string.IsNullOrWhiteSpace(env_pin))
        {
            values.admin.master_pin = env_pin.Trim();
        }

        string? env_salt = Environment.GetEnvironmentVariable("ADMIN_SALT_KEY");
        if (!string.IsNullOrWhiteSpace(env_salt))
        {
            values.admin.salt_key = env_salt.Trim();
        }

        string? env_key = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (!string.IsNullOrWhiteSpace(env_key))
        {
            values.gemini.api_key = env_key.Trim();
        }

        string? env_model = Environment.GetEnvironmentVariable("GEMINI_MODEL");
        if (!string.IsNullOrWhiteSpace(env_model))
        {
            values.gemini.model = env_model.Trim();
        }

        string? env_frontend = Environment.GetEnvironmentVariable("NIJEX_APP_URL");
        if (!string.IsNullOrWhiteSpace(env_frontend))
        {
            values.client.frontend_url = env_frontend.Trim();
        }

        string? env_backend = Environment.GetEnvironmentVariable("NIJEX_BACKEND_URL");
        if (!string.IsNullOrWhiteSpace(env_backend))
        {
            values.client.backend_url = env_backend.Trim();
        }
    }
}
