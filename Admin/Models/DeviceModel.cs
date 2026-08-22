using System;

namespace InterviewBackend.Admin;

/// <summary>
/// Domain model representing a registered laptop or client device.
/// </summary>
public class DeviceModel
{
    /// <summary>
    /// Unique hardware device identifier.
    /// </summary>
    public required string device_id { get; set; }

    /// <summary>
    /// Laptop machine name.
    /// </summary>
    public string machine_name { get; set; } = "Unknown Device";

    /// <summary>
    /// Operating system username.
    /// </summary>
    public string user_name { get; set; } = "Unknown User";

    /// <summary>
    /// Operating system version.
    /// </summary>
    public string os_version { get; set; } = "Windows";

    /// <summary>
    /// Indicates whether access for this device has been revoked by the administrator.
    /// </summary>
    public bool is_revoked { get; set; }

    /// <summary>
    /// Optional reason for access revocation.
    /// </summary>
    public string? revocation_reason { get; set; }

    /// <summary>
    /// Timestamp when the device was first registered.
    /// </summary>
    public DateTime registered_at { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Timestamp of most recent activity.
    /// </summary>
    public DateTime last_seen_at { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Computes whether the device is currently active/online based on a 45-second heartbeat window.
    /// </summary>
    public bool is_online => (DateTime.UtcNow - last_seen_at).TotalSeconds < 45;
}
