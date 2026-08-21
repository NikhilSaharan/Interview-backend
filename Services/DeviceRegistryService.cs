using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using InterviewBackend.Models;

namespace InterviewBackend.Services;

public interface IDeviceRegistryService
{
    RegisteredDevice RegisterOrUpdate(RegisterDeviceRequest request);
    (bool isAllowed, bool isRevoked, string? reason) CheckDeviceStatus(string deviceId);
    IEnumerable<RegisteredDevice> GetAllDevices();
    bool ToggleDeviceRevocation(string deviceId, bool isRevoked, string? reason);
    bool ValidateAdminPin(string pin);
}

public class DeviceRegistryService : IDeviceRegistryService
{
    private const string MASTER_ADMIN_PIN = "3666";
    private readonly ConcurrentDictionary<string, RegisteredDevice> _devices = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _storageFilePath;
    private readonly object _lock = new();

    public DeviceRegistryService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dir = Path.Combine(appData, "DSAMentorBackend");
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
        _storageFilePath = Path.Combine(dir, "registered_devices.json");
        LoadFromFile();
    }

    public bool ValidateAdminPin(string pin)
    {
        return !string.IsNullOrWhiteSpace(pin) && pin.Trim() == MASTER_ADMIN_PIN;
    }

    public RegisteredDevice RegisterOrUpdate(RegisterDeviceRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DeviceId))
            throw new ArgumentException("DeviceId cannot be empty.");

        string key = request.DeviceId.Trim().ToUpperInvariant();

        var device = _devices.AddOrUpdate(
            key,
            addValueFactory: k => new RegisteredDevice
            {
                DeviceId = k,
                MachineName = request.MachineName ?? "Unknown PC",
                UserName = request.UserName ?? "Unknown User",
                OsVersion = request.OsVersion ?? "Windows",
                RegisteredAt = DateTime.UtcNow,
                LastSeenAt = DateTime.UtcNow,
                IsRevoked = false
            },
            updateValueFactory: (k, existing) =>
            {
                existing.LastSeenAt = DateTime.UtcNow;
                if (!string.IsNullOrWhiteSpace(request.MachineName)) existing.MachineName = request.MachineName;
                if (!string.IsNullOrWhiteSpace(request.UserName)) existing.UserName = request.UserName;
                if (!string.IsNullOrWhiteSpace(request.OsVersion)) existing.OsVersion = request.OsVersion;
                return existing;
            }
        );

        SaveToFile();
        return device;
    }

    public (bool isAllowed, bool isRevoked, string? reason) CheckDeviceStatus(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return (false, true, "Empty Device ID");

        string key = deviceId.Trim().ToUpperInvariant();
        if (_devices.TryGetValue(key, out var device))
        {
            device.LastSeenAt = DateTime.UtcNow;
            if (device.IsRevoked)
            {
                return (false, true, device.RevocationReason ?? "Administrator has revoked access for this laptop.");
            }
            return (true, false, null);
        }

        // If not registered in cloud yet, allow it to self-register
        return (true, false, null);
    }

    public IEnumerable<RegisteredDevice> GetAllDevices()
    {
        return _devices.Values.OrderByDescending(d => d.LastSeenAt).ToList();
    }

    public bool ToggleDeviceRevocation(string deviceId, bool isRevoked, string? reason)
    {
        if (string.IsNullOrWhiteSpace(deviceId)) return false;

        string key = deviceId.Trim().ToUpperInvariant();
        if (_devices.TryGetValue(key, out var device))
        {
            device.IsRevoked = isRevoked;
            device.RevocationReason = isRevoked ? (reason ?? "Access revoked by Admin") : null;
            SaveToFile();
            return true;
        }

        // If device isn't in dictionary yet, create it as revoked
        var newDevice = new RegisteredDevice
        {
            DeviceId = key,
            IsRevoked = isRevoked,
            RevocationReason = isRevoked ? (reason ?? "Access revoked by Admin") : null,
            MachineName = "Pre-revoked Device",
            RegisteredAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow
        };
        _devices[key] = newDevice;
        SaveToFile();
        return true;
    }

    private void LoadFromFile()
    {
        lock (_lock)
        {
            try
            {
                if (File.Exists(_storageFilePath))
                {
                    string json = File.ReadAllText(_storageFilePath);
                    var list = JsonSerializer.Deserialize<List<RegisteredDevice>>(json);
                    if (list != null)
                    {
                        foreach (var item in list)
                        {
                            _devices[item.DeviceId.ToUpperInvariant()] = item;
                        }
                    }
                }
            }
            catch { }
        }
    }

    private void SaveToFile()
    {
        lock (_lock)
        {
            try
            {
                string json = JsonSerializer.Serialize(_devices.Values.ToList(), new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_storageFilePath, json);
            }
            catch { }
        }
    }
}
