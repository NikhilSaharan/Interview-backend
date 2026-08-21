namespace InterviewBackend.Admin;

/// <summary>
/// DTO contract for registering or heartbeating a client device with the cloud server.
/// </summary>
public partial class DeviceRegisterDto
{
    /// <summary>
    /// Unique hardware device identifier.
    /// </summary>
    public required string device_id { get; set; }

    /// <summary>
    /// Optional machine host name.
    /// </summary>
    public string? machine_name { get; set; }

    /// <summary>
    /// Optional operating system user name.
    /// </summary>
    public string? user_name { get; set; }

    /// <summary>
    /// Optional operating system version name.
    /// </summary>
    public string? os_version { get; set; }
}
