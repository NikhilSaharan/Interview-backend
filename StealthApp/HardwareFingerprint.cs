using System;
using System.Management;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace StealthApp;

public static class HardwareFingerprint
{
    private static string? _cachedDeviceId;

    public static string GetDeviceId()
    {
        if (!string.IsNullOrEmpty(_cachedDeviceId))
            return _cachedDeviceId;

        var sb = new StringBuilder();

        // 1. Motherboard UUID / Serial
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT UUID FROM Win32_ComputerSystemProduct");
            foreach (ManagementObject mo in searcher.Get())
            {
                var uuid = mo["UUID"]?.ToString();
                if (!string.IsNullOrWhiteSpace(uuid) && uuid != "FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF")
                {
                    sb.Append(uuid).Append('|');
                    break;
                }
            }
        }
        catch { }

        // 2. CPU Processor ID
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT ProcessorId FROM Win32_Processor");
            foreach (ManagementObject mo in searcher.Get())
            {
                var procId = mo["ProcessorId"]?.ToString();
                if (!string.IsNullOrWhiteSpace(procId))
                {
                    sb.Append(procId).Append('|');
                    break;
                }
            }
        }
        catch { }

        // 3. Windows Machine GUID from Registry (Always unique per installation)
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            var guid = key?.GetValue("MachineGuid")?.ToString();
            if (!string.IsNullOrWhiteSpace(guid))
            {
                sb.Append(guid).Append('|');
            }
        }
        catch { }

        // Fallback if hardware query is blocked
        if (sb.Length == 0)
        {
            sb.Append(Environment.MachineName).Append('|').Append(Environment.UserName);
        }

        // SHA-256 Hash
        using var sha256 = SHA256.Create();
        byte[] hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));

        // Format as: DEV-XXXX-XXXX-XXXX
        string hex = Convert.ToHexString(hashBytes).ToUpperInvariant();
        _cachedDeviceId = $"DEV-{hex.Substring(0, 4)}-{hex.Substring(4, 4)}-{hex.Substring(8, 4)}";
        return _cachedDeviceId;
    }
}
