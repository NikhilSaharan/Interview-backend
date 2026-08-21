namespace InterviewBackend.Admin;

/// <summary>
/// DTO contract for administrative revocation or restoration of device access.
/// </summary>
public partial class DeviceAccessToggleDto
{
    /// <summary>
    /// Master administrative PIN required to perform access modifications.
    /// </summary>
    public required string pin { get; set; }

    /// <summary>
    /// Target hardware device identifier.
    /// </summary>
    public required string device_id { get; set; }

    /// <summary>
    /// Revocation flag: true to block the device, false to restore access.
    /// </summary>
    public required bool is_revoked { get; set; }

    /// <summary>
    /// Optional administrative reason for the access revocation.
    /// </summary>
    public string? reason { get; set; }
}
