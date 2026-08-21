using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using InterviewBackend.Infra.Configuration;

namespace NijexExe.Licensing;

/// <summary>
/// Handles Render-powered online licensing, local encrypted persistence, and remote cloud validation.
/// </summary>
public static class LicenseManager
{
    private static readonly string _license_directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Nijex"
    );

    private static readonly string _license_file_path = Path.Combine(_license_directory, "license.dat");
    private static readonly HttpClient _http_client = new() { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>
    /// Generates a hardware license key by calling the Render cloud backend securely.
    /// </summary>
    public static async Task<string> GenerateLicenseKeyOnlineAsync(string deviceId, string masterPin)
    {
        var payload = new
        {
            pin = masterPin.Trim(),
            device_id = deviceId.Trim()
        };

        var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var response = await _http_client.PostAsync($"{AppSettings.values.client.backend_url}/generate-key", content);

        if (!response.IsSuccessStatusCode)
        {
            string err = await response.Content.ReadAsStringAsync();
            throw new UnauthorizedAccessException("Key Generation Denied: Invalid Master PIN or server connection failure.");
        }

        string json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("license_key", out var keyProp))
        {
            return keyProp.GetString()!;
        }

        throw new Exception("Malformed key generation response from server.");
    }

    /// <summary>
    /// Verifies candidate's license key with Render cloud backend and activates this machine.
    /// </summary>
    public static async Task<bool> VerifyAndActivateLicenseOnlineAsync(string licenseKey)
    {
        string device_id = HardwareFingerprint.GetDeviceId();
        var payload = new
        {
            device_id,
            license_key = licenseKey.Trim().ToUpperInvariant(),
            machine_name = Environment.MachineName,
            user_name = Environment.UserName,
            os_version = Environment.OSVersion.ToString()
        };

        var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var response = await _http_client.PostAsync($"{AppSettings.values.client.backend_url}/verify-key", content);

        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        SaveLicenseLocally(licenseKey);
        return true;
    }

    /// <summary>
    /// Encrypts and persists the license locally using Windows DPAPI.
    /// </summary>
    public static void SaveLicenseLocally(string licenseKey)
    {
        string device_id = HardwareFingerprint.GetDeviceId();
        string payload = $"{device_id}|{licenseKey.Trim().ToUpperInvariant()}|{DateTime.UtcNow:O}";

        byte[] plain_bytes = Encoding.UTF8.GetBytes(payload);
        byte[] encrypted_bytes = ProtectedData.Protect(plain_bytes, null, DataProtectionScope.CurrentUser);

        if (!Directory.Exists(_license_directory))
        {
            Directory.CreateDirectory(_license_directory);
        }

        File.WriteAllBytes(_license_file_path, encrypted_bytes);
    }

    /// <summary>
    /// Checks whether this machine has an active, non-revoked license.
    /// </summary>
    public static bool IsActivated(out string? errorReason)
    {
        errorReason = null;

        if (!File.Exists(_license_file_path))
        {
            errorReason = "No license found. Device activation required.";
            return false;
        }

        try
        {
            byte[] encrypted_bytes = File.ReadAllBytes(_license_file_path);
            byte[] plain_bytes = ProtectedData.Unprotect(encrypted_bytes, null, DataProtectionScope.CurrentUser);
            string payload = Encoding.UTF8.GetString(plain_bytes);

            var parts = payload.Split('|');
            if (parts.Length < 2)
            {
                errorReason = "Corrupted license data.";
                return false;
            }

            string saved_device_id = parts[0];
            string saved_key = parts[1];
            string current_device_id = HardwareFingerprint.GetDeviceId();

            // 1. Hardware Fingerprint Lock Check
            if (!string.Equals(saved_device_id, current_device_id, StringComparison.OrdinalIgnoreCase))
            {
                errorReason = "Unauthenticated Device! This license is bound to a different machine.";
                return false;
            }

            // 2. Remote Cloud Revocation Check
            try
            {
                var task = _http_client.GetAsync($"{AppSettings.values.client.backend_url}/check?deviceId={Uri.EscapeDataString(current_device_id)}");
                if (task.Wait(TimeSpan.FromSeconds(3)))
                {
                    var response = task.Result;
                    if (response.IsSuccessStatusCode)
                    {
                        var json = response.Content.ReadAsStringAsync().Result;
                        using var doc = JsonDocument.Parse(json);
                        bool is_revoked = false;
                        if (doc.RootElement.TryGetProperty("is_revoked", out var r1))
                        {
                            is_revoked = r1.GetBoolean();
                        }
                        else if (doc.RootElement.TryGetProperty("isRevoked", out var r2))
                        {
                            is_revoked = r2.GetBoolean();
                        }

                        if (is_revoked)
                        {
                            string reason = doc.RootElement.TryGetProperty("reason", out var rProp) ? rProp.GetString() ?? "Access Revoked" : "Access Revoked";
                            errorReason = $"⛔ ACCESS REVOKED: {reason}";
                            return false;
                        }
                    }
                }
            }
            catch { }

            return true;
        }
        catch (Exception ex)
        {
            errorReason = "License verification error: " + ex.Message;
            return false;
        }
    }
}
