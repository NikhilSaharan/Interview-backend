using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using InterviewBackend.Infra.Configuration;
using InterviewBackend.Infra.Diagnostics.Errors;

namespace InterviewBackend.Admin;

/// <summary>
/// Domain service responsible for administrative operations, device licensing, and remote revocation.
/// </summary>
public partial class AdminService
{
    private readonly string _storage_file_path;
    private readonly object _lock_obj = new();
    private readonly ConcurrentDictionary<string, DeviceModel> _devices = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the AdminService class.
    /// </summary>
    public AdminService()
    {
        string local_app_data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string data_dir = Path.Combine(local_app_data, "NijexServer");

        if (!Directory.Exists(data_dir))
        {
            Directory.CreateDirectory(data_dir);
        }

        _storage_file_path = Path.Combine(data_dir, "registered_devices.json");
        _LoadDevicesFromDisk();
    }

    /// <summary>
    /// Registers or updates the heartbeat timestamp of a client device.
    /// </summary>
    public DeviceModel RegisterDevice(DeviceRegisterDto dto)
    {
        // 1. Normalize key
        string key = dto.device_id.Trim().ToUpperInvariant();

        // 2. Add or update record in registry
        DeviceModel device = _devices.AddOrUpdate(
            key,
            addValueFactory: k => new DeviceModel
            {
                device_id = k,
                machine_name = dto.machine_name ?? "Unknown Device",
                user_name = dto.user_name ?? "Unknown User",
                os_version = dto.os_version ?? "Windows",
                is_revoked = false,
                registered_at = DateTime.UtcNow,
                last_seen_at = DateTime.UtcNow
            },
            updateValueFactory: (k, existing) =>
            {
                existing.last_seen_at = DateTime.UtcNow;
                if (!string.IsNullOrWhiteSpace(dto.machine_name)) existing.machine_name = dto.machine_name;
                if (!string.IsNullOrWhiteSpace(dto.user_name)) existing.user_name = dto.user_name;
                if (!string.IsNullOrWhiteSpace(dto.os_version)) existing.os_version = dto.os_version;
                return existing;
            }
        );

        _SaveDevicesToDisk();
        return device;
    }

    /// <summary>
    /// Verifies whether a device is authorized to run or has been revoked.
    /// </summary>
    public DeviceStatusModel CheckDeviceStatus(string deviceId)
    {
        // 1. Sanitize key
        string key = deviceId.Trim().ToUpperInvariant();

        // 2. Query device in registry
        if (_devices.TryGetValue(key, out var device))
        {
            device.last_seen_at = DateTime.UtcNow;
            if (device.is_revoked)
            {
                DeviceStatusModel revoked_status = new()
                {
                    is_allowed = false,
                    is_revoked = true,
                    reason = device.revocation_reason ?? "Access revoked by Administrator."
                };
                return revoked_status;
            }
        }

        DeviceStatusModel active_status = new()
        {
            is_allowed = true,
            is_revoked = false,
            reason = null
        };
        return active_status;
    }

    /// <summary>
    /// Retrieves all authorized and revoked devices for the admin panel.
    /// </summary>
    public IEnumerable<DeviceModel> GetAdminDeviceList(string pin)
    {
        // 1. Validate master PIN against AppSettings
        _ValidateAdminPin(pin);

        // 2. Query all devices ordered by recent activity
        var list = _devices.Values.OrderByDescending(d => d.last_seen_at).ToList();
        return list;
    }

    /// <summary>
    /// Remotely revokes or restores access for a specific laptop.
    /// </summary>
    public bool ToggleDeviceAccess(DeviceAccessToggleDto dto)
    {
        // 1. Validate master PIN against AppSettings
        _ValidateAdminPin(dto.pin);

        // 2. Query target device
        string key = dto.device_id.Trim().ToUpperInvariant();

        if (_devices.TryGetValue(key, out var device))
        {
            device.is_revoked = dto.is_revoked;
            device.revocation_reason = dto.is_revoked ? (dto.reason ?? "Access revoked by Administrator") : null;
            _SaveDevicesToDisk();
            return true;
        }

        // Pre-create device record if revoked prior to first registration
        DeviceModel new_device = new()
        {
            device_id = key,
            is_revoked = dto.is_revoked,
            revocation_reason = dto.is_revoked ? (dto.reason ?? "Access revoked by Administrator") : null,
            machine_name = "Pre-registered Device",
            registered_at = DateTime.UtcNow,
            last_seen_at = DateTime.UtcNow
        };
        _devices[key] = new_device;
        _SaveDevicesToDisk();
        return true;
    }

    /// <summary>
    /// Generates a deterministic license key using Render's secret salt and validates the Master PIN.
    /// </summary>
    public string GenerateDeviceKey(DeviceKeyGenerateDto dto)
    {
        _ValidateAdminPin(dto.pin);

        string salt = AppSettings.values.admin.salt_key;
        if (string.IsNullOrWhiteSpace(salt))
        {
            salt = "NIJEX_STEALTH_CORE_SECURE_SALT_991823_v1";
        }

        string clean_device_id = dto.device_id.Trim().ToUpperInvariant().Replace("-", "").Replace("DEV", "");
        byte[] key_bytes = System.Text.Encoding.UTF8.GetBytes(salt);

        using var hmac = new System.Security.Cryptography.HMACSHA256(key_bytes);
        byte[] hash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(clean_device_id));
        string hex = Convert.ToHexString(hash).ToUpperInvariant();

        return $"NIJEX-{hex.Substring(0, 4)}-{hex.Substring(4, 4)}-{hex.Substring(8, 4)}-{hex.Substring(12, 4)}";
    }

    /// <summary>
    /// Validates a license key provided by a candidate against the server's cryptographic salt.
    /// </summary>
    public bool VerifyDeviceKey(DeviceKeyVerifyDto dto)
    {
        string salt = AppSettings.values.admin.salt_key;
        if (string.IsNullOrWhiteSpace(salt))
        {
            salt = "NIJEX_STEALTH_CORE_SECURE_SALT_991823_v1";
        }

        string clean_device_id = dto.device_id.Trim().ToUpperInvariant().Replace("-", "").Replace("DEV", "");
        byte[] key_bytes = System.Text.Encoding.UTF8.GetBytes(salt);

        using var hmac = new System.Security.Cryptography.HMACSHA256(key_bytes);
        byte[] hash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(clean_device_id));
        string hex = Convert.ToHexString(hash).ToUpperInvariant();

        string expected_key = $"NIJEX-{hex.Substring(0, 4)}-{hex.Substring(4, 4)}-{hex.Substring(8, 4)}-{hex.Substring(12, 4)}";
        bool is_valid = string.Equals(expected_key, dto.license_key.Trim(), StringComparison.OrdinalIgnoreCase);

        if (is_valid)
        {
            // Auto register/update device in live registry
            RegisterDevice(new DeviceRegisterDto
            {
                device_id = dto.device_id,
                machine_name = dto.machine_name,
                user_name = dto.user_name,
                os_version = dto.os_version
            });
        }

        return is_valid;
    }

    /// <summary>
    /// Removes a device record from the registered devices registry.
    /// </summary>
    public bool DeleteDevice(string deviceId, string pin)
    {
        _ValidateAdminPin(pin);
        string key = deviceId.Trim().ToUpperInvariant();
        bool removed = _devices.TryRemove(key, out _);
        if (removed)
        {
            _SaveDevicesToDisk();
        }
        return removed;
    }

    private static void _ValidateAdminPin(string pin)
    {
        string expected_pin = AppSettings.values.admin.master_pin;

        if (string.IsNullOrWhiteSpace(expected_pin) || string.IsNullOrWhiteSpace(pin) || !string.Equals(pin.Trim(), expected_pin.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new NijexUnauthorizedException("Invalid Master Admin PIN! Access denied.");
        }
    }

    private void _LoadDevicesFromDisk()
    {
        lock (_lock_obj)
        {
            try
            {
                if (File.Exists(_storage_file_path))
                {
                    string json = File.ReadAllText(_storage_file_path);
                    var list = JsonSerializer.Deserialize<List<DeviceModel>>(json);
                    if (list != null)
                    {
                        foreach (var item in list)
                        {
                            _devices[item.device_id.ToUpperInvariant()] = item;
                        }
                    }
                }
            }
            catch { }
        }
    }

    private void _SaveDevicesToDisk()
    {
        lock (_lock_obj)
        {
            try
            {
                string json = JsonSerializer.Serialize(_devices.Values.ToList(), new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_storage_file_path, json);
            }
            catch { }
        }
    }
}
