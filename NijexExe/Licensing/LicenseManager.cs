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
/// Handles offline cryptographic verification, local license persistence, and remote cloud validation.
/// </summary>
public static class LicenseManager
{
    private static readonly string _license_directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Nijex"
    );

    private static readonly string _license_file_path = Path.Combine(_license_directory, "license.dat");
    private static readonly HttpClient _http_client = new() { Timeout = TimeSpan.FromSeconds(8) };

    /// <summary>
    /// Generates a hardware-locked license key using HMAC-SHA256.
    /// </summary>
    public static string GenerateLicenseKey(string deviceId, string masterPin)
    {
        string expected_pin = AppSettings.values.admin.master_pin;
        if (masterPin.Trim() != expected_pin.Trim())
        {
            throw new UnauthorizedAccessException("Invalid Master PIN! Key generation denied.");
        }

        string clean_device_id = deviceId.Trim().ToUpperInvariant().Replace("-", "").Replace("DEV", "");
        byte[] key_bytes = Encoding.UTF8.GetBytes(AppSettings.values.admin.salt_key + masterPin.Trim());

        using var hmac = new HMACSHA256(key_bytes);
        byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(clean_device_id));
        string hex = Convert.ToHexString(hash).ToUpperInvariant();

        string license_key = $"NIJEX-{hex.Substring(0, 4)}-{hex.Substring(4, 4)}-{hex.Substring(8, 4)}-{hex.Substring(12, 4)}";
        return license_key;
    }

    /// <summary>
    /// Verifies if a given license key is valid for this machine.
    /// </summary>
    public static bool VerifyLicenseKey(string deviceId, string licenseKey)
    {
        if (string.IsNullOrWhiteSpace(licenseKey) || string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

        try
        {
            string expected_key = GenerateLicenseKey(deviceId, AppSettings.values.admin.master_pin);
            string provided_key = licenseKey.Trim().ToUpperInvariant();
            bool is_match = string.Equals(expected_key, provided_key, StringComparison.OrdinalIgnoreCase);
            return is_match;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Encrypts and persists the license locally using Windows DPAPI and registers with cloud backend.
    /// </summary>
    public static void SaveLicense(string licenseKey)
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

        // Register device asynchronously with cloud server
        _ = Task.Run(async () =>
        {
            try
            {
                var body = JsonSerializer.Serialize(new
                {
                    device_id,
                    machine_name = Environment.MachineName,
                    user_name = Environment.UserName,
                    os_version = Environment.OSVersion.ToString()
                });
                var content = new StringContent(body, Encoding.UTF8, "application/json");
                await _http_client.PostAsync($"{AppSettings.values.client.backend_url}/register", content);
            }
            catch { }
        });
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

            // 2. Cryptographic Signature Check
            if (!VerifyLicenseKey(current_device_id, saved_key))
            {
                errorReason = "Invalid license key signature.";
                return false;
            }

            // 3. Remote Cloud Revocation Check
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
