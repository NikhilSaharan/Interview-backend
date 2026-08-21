namespace InterviewBackend.Infra.Pipeline;

/// <summary>
/// Defines a contract for DTO objects that sanitize their input strings prior to validation.
/// </summary>
public interface ISanitizable
{
    /// <summary>
    /// Sanitizes all string and nested sanitizable properties within the DTO.
    /// </summary>
    void Sanitize();
}
