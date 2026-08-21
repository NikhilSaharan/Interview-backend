using InterviewBackend.Infra.Pipeline;
using InterviewBackend.Infra.Utilities;

namespace InterviewBackend.Admin;

public partial class DeviceAccessToggleDto : ISanitizable
{
    /// <summary>
    /// Sanitizes administrative device access toggle fields.
    /// </summary>
    public void Sanitize()
    {
        pin = pin.Trim();
        device_id = device_id.ExtNormalizeSpaces().ToUpperInvariant();

        if (!string.IsNullOrWhiteSpace(reason))
        {
            reason = reason.ExtNormalizeSpaces();
        }
        else
        {
            reason = null;
        }
    }
}
