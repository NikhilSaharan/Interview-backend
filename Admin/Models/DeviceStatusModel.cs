namespace InterviewBackend.Admin;

/// <summary>
/// Domain model representing the authorization status of a client device.
/// </summary>
public class DeviceStatusModel
{
    /// <summary>
    /// Indicates whether the device is permitted to run.
    /// </summary>
    public bool is_allowed { get; set; } = true;

    /// <summary>
    /// Indicates whether the device has been explicitly blocked/revoked.
    /// </summary>
    public bool is_revoked { get; set; }

    /// <summary>
    /// Informational or error reason if access is denied.
    /// </summary>
    public string? reason { get; set; }
}
