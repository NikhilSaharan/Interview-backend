namespace InterviewBackend.Admin;

/// <summary>
/// DTO for requesting a hardware license key generation from the admin master PIN.
/// </summary>
public class DeviceKeyGenerateDto
{
    public required string pin { get; set; }
    public required string device_id { get; set; }
}
