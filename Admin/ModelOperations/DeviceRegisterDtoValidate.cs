using FluentValidation;

namespace InterviewBackend.Admin;

/// <summary>
/// FluentValidation rules for DeviceRegisterDto.
/// </summary>
public class DeviceRegisterDtoValidate : AbstractValidator<DeviceRegisterDto>
{
    public DeviceRegisterDtoValidate()
    {
        RuleFor(x => x.device_id)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Device ID is required.")
            .MinimumLength(6)
            .WithMessage("Device ID is too short.");
    }
}
