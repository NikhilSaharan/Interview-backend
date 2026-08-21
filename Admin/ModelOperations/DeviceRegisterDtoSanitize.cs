using InterviewBackend.Infra.Pipeline;
using InterviewBackend.Infra.Utilities;

namespace InterviewBackend.Admin;

public partial class DeviceRegisterDto : ISanitizable
{
    /// <summary>
    /// Sanitizes and normalizes incoming device registration fields.
    /// </summary>
    public void Sanitize()
    {
        device_id = device_id.ExtNormalizeSpaces().ToUpperInvariant();

        if (!string.IsNullOrWhiteSpace(machine_name))
        {
            machine_name = machine_name.ExtNormalizeSpaces();
        }
        else
        {
            machine_name = null;
        }

        if (!string.IsNullOrWhiteSpace(user_name))
        {
            user_name = user_name.ExtNormalizeSpaces();
        }
        else
        {
            user_name = null;
        }

        if (!string.IsNullOrWhiteSpace(os_version))
        {
            os_version = os_version.ExtNormalizeSpaces();
        }
        else
        {
            os_version = null;
        }
    }
}
