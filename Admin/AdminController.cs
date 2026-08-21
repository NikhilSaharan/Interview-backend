using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace InterviewBackend.Admin;

/// <summary>
/// Controller for administrative operations, device registration, and remote access management.
/// </summary>
[ApiController]
[Route("admin/devices")]
public class AdminController(AdminService admin_service) : ControllerBase
{
    /// <summary>
    /// Registers or updates heartbeat for a client device.
    /// </summary>
    [HttpPost("register")]
    public IResult RegisterDevice(DeviceRegisterDto dto)
    {
        DeviceModel device = admin_service.RegisterDevice(dto);
        return TypedResults.Ok(device);
    }

    /// <summary>
    /// Checks authorization and revocation status of a device ID.
    /// </summary>
    [HttpGet("check")]
    public IResult CheckStatus([FromQuery] string deviceId)
    {
        DeviceStatusModel status = admin_service.CheckDeviceStatus(deviceId);
        return TypedResults.Ok(status);
    }

    /// <summary>
    /// Retrieves all authorized and revoked devices for the admin panel.
    /// </summary>
    [HttpGet("list")]
    public IResult GetAdminList([FromQuery] string pin)
    {
        var devices = admin_service.GetAdminDeviceList(pin);
        return TypedResults.Ok(devices);
    }

    /// <summary>
    /// Toggles access authorization for a target laptop.
    /// </summary>
    [HttpPost("toggle-access")]
    public IResult ToggleAccess(DeviceAccessToggleDto dto)
    {
        bool success = admin_service.ToggleDeviceAccess(dto);
        var result = new { success, device_id = dto.device_id, is_revoked = dto.is_revoked };
        return TypedResults.Ok<object>(result);
    }
}
