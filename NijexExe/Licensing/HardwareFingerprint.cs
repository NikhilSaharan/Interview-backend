using System;
using System.Management;
using System.Security.Cryptography;
using System.Text;

namespace NijexExe.Licensing;

/// <summary>
/// Generates deterministic hardware fingerprint identifiers for client machine licensing.
/// </summary>
public static class HardwareFingerprint
{
    /// <summary>
    /// Computes a unique, hardware-bound identifier for the current laptop.
    /// </summary>
    public static string GetDeviceId()
    {
        try
        {
            string cpuId = _GetHardwareProperty("Win32_Processor", "ProcessorId");
            string biosSerial = _GetHardwareProperty("Win32_BIOS", "SerialNumber");
            string diskSerial = _GetHardwareProperty("Win32_DiskDrive", "SerialNumber");

            string rawFingerprint = $"{cpuId}|{biosSerial}|{diskSerial}|{Environment.MachineName}";

            using var sha256 = SHA256.Create();
            byte[] hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(rawFingerprint));
            string hexString = Convert.ToHexString(hashBytes).ToUpperInvariant();

            string deviceId = $"DEV-{hexString.Substring(0, 4)}-{hexString.Substring(4, 4)}-{hexString.Substring(8, 4)}";
            return deviceId;
        }
        catch
        {
            string fallback = $"{Environment.MachineName}-{Environment.UserName}".ToUpperInvariant();
            using var sha256 = SHA256.Create();
            byte[] hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(fallback));
            string hexString = Convert.ToHexString(hashBytes).ToUpperInvariant();

            string deviceId = $"DEV-{hexString.Substring(0, 4)}-{hexString.Substring(4, 4)}-{hexString.Substring(8, 4)}";
            return deviceId;
        }
    }

    private static string _GetHardwareProperty(string wmiClass, string propertyName)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher($"SELECT {propertyName} FROM {wmiClass}");
            foreach (var item in searcher.Get())
            {
                var val = item[propertyName];
                if (val != null && !string.IsNullOrWhiteSpace(val.ToString()))
                {
                    string prop = val.ToString()!.Trim();
                    return prop;
                }
            }
        }
        catch { }

        string empty = "UNKNOWN";
        return empty;
    }
}
