using FluentValidation;

namespace InterviewBackend.Admin;

/// <summary>
/// FluentValidation rules for DeviceAccessToggleDto.
/// </summary>
public class DeviceAccessToggleDtoValidate : AbstractValidator<DeviceAccessToggleDto>
{
    public DeviceAccessToggleDtoValidate()
    {
        RuleFor(x => x.pin)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Master PIN is required.");

        RuleFor(x => x.device_id)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Device ID is required.");
    }
}
