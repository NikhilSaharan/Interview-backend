using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace StealthApp;

public static class LicenseManager
{
    public const string ADMIN_MASTER_PIN = "3666";
    private const string HMAC_SALT = "DSA_MENTOR_STEALTH_CORE_SECURE_SALT_991823_v1";
    public const string API_BASE_URL = "https://interview-backend-lr88.onrender.com/api/dsa";

    private static readonly string LicenseDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DSAMentor"
    );

    private static readonly string LicenseFilePath = Path.Combine(LicenseDirectory, "license.dat");
    private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(8) };

    public static string GenerateLicenseKey(string deviceId, string masterPin)
    {
        if (masterPin.Trim() != ADMIN_MASTER_PIN)
        {
            throw new UnauthorizedAccessException("Invalid Master PIN! Key generation denied.");
        }

        string cleanDeviceId = deviceId.Trim().ToUpperInvariant().Replace("-", "").Replace("DEV", "");
        byte[] keyBytes = Encoding.UTF8.GetBytes(HMAC_SALT + masterPin.Trim());

        using var hmac = new HMACSHA256(keyBytes);
        byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(cleanDeviceId));
        string hex = Convert.ToHexString(hash).ToUpperInvariant();

        return $"DSA-{hex.Substring(0, 4)}-{hex.Substring(4, 4)}-{hex.Substring(8, 4)}-{hex.Substring(12, 4)}";
    }

    public static bool VerifyLicenseKey(string deviceId, string licenseKey)
    {
        if (string.IsNullOrWhiteSpace(licenseKey) || string.IsNullOrWhiteSpace(deviceId))
            return false;

        try
        {
            string expectedKey = GenerateLicenseKey(deviceId, ADMIN_MASTER_PIN);
            string formattedProvidedKey = licenseKey.Trim().ToUpperInvariant();
            return string.Equals(expectedKey, formattedProvidedKey, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static void SaveLicense(string licenseKey)
    {
        string deviceId = HardwareFingerprint.GetDeviceId();
        string payload = $"{deviceId}|{licenseKey.Trim().ToUpperInvariant()}|{DateTime.UtcNow:O}";

        byte[] plainBytes = Encoding.UTF8.GetBytes(payload);
        byte[] encryptedBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);

        if (!Directory.Exists(LicenseDirectory))
        {
            Directory.CreateDirectory(LicenseDirectory);
        }

        File.WriteAllBytes(LicenseFilePath, encryptedBytes);

        // Register device in cloud backend
        _ = Task.Run(async () =>
        {
            try
            {
                var body = JsonSerializer.Serialize(new
                {
                    deviceId,
                    machineName = Environment.MachineName,
                    userName = Environment.UserName,
                    osVersion = Environment.OSVersion.ToString()
                });
                var content = new StringContent(body, Encoding.UTF8, "application/json");
                await _httpClient.PostAsync($"{API_BASE_URL}/devices/register", content);
            }
            catch { }
        });
    }

    public static bool IsActivated(out string? errorReason)
    {
        errorReason = null;

        if (!File.Exists(LicenseFilePath))
        {
            errorReason = "No license found on this device.";
            return false;
        }

        try
        {
            byte[] encryptedBytes = File.ReadAllBytes(LicenseFilePath);
            byte[] plainBytes = ProtectedData.Unprotect(encryptedBytes, null, DataProtectionScope.CurrentUser);
            string payload = Encoding.UTF8.GetString(plainBytes);

            var parts = payload.Split('|');
            if (parts.Length < 2)
            {
                errorReason = "Corrupted license data.";
                return false;
            }

            string savedDeviceId = parts[0];
            string savedKey = parts[1];
            string currentDeviceId = HardwareFingerprint.GetDeviceId();

            // 1. Hardware Fingerprint Lock Check
            if (!string.Equals(savedDeviceId, currentDeviceId, StringComparison.OrdinalIgnoreCase))
            {
                errorReason = "Unauthenticated Device! This license is bound to a different machine.";
                return false;
            }

            // 2. Cryptographic Signature Check
            if (!VerifyLicenseKey(currentDeviceId, savedKey))
            {
                errorReason = "Invalid license key signature.";
                return false;
            }

            // 3. Remote Cloud Revocation Check (Sync with server)
            try
            {
                var task = _httpClient.GetAsync($"{API_BASE_URL}/devices/check?deviceId={Uri.EscapeDataString(currentDeviceId)}");
                if (task.Wait(TimeSpan.FromSeconds(3)))
                {
                    var response = task.Result;
                    if (response.IsSuccessStatusCode)
                    {
                        var json = response.Content.ReadAsStringAsync().Result;
                        using var doc = JsonDocument.Parse(json);
                        if (doc.RootElement.TryGetProperty("isRevoked", out var revokedProp) && revokedProp.GetBoolean())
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
