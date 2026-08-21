using System;

namespace InterviewBackend.Models;

public class RegisteredDevice
{
    public string DeviceId { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string OsVersion { get; set; } = string.Empty;
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
    public bool IsRevoked { get; set; } = false;
    public string? RevocationReason { get; set; }
}

public class RegisterDeviceRequest
{
    public string DeviceId { get; set; } = string.Empty;
    public string? MachineName { get; set; }
    public string? UserName { get; set; }
    public string? OsVersion { get; set; }
}

public class ToggleDeviceAccessRequest
{
    public string Pin { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public bool IsRevoked { get; set; }
    public string? Reason { get; set; }
}
