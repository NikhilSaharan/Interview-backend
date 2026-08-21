namespace InterviewBackend.Admin;

/// <summary>
/// DTO for validating a candidate device's license key against the cloud salt.
/// </summary>
public class DeviceKeyVerifyDto
{
    public required string device_id { get; set; }
    public required string license_key { get; set; }
    public string? machine_name { get; set; }
    public string? user_name { get; set; }
    public string? os_version { get; set; }
}
