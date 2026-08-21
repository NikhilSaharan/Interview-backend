using System.Text.Json.Serialization;

namespace InterviewBackend.Infra.Diagnostics.Errors;

/// <summary>
/// Represents the standard structured JSON error response payload.
/// </summary>
public class ErrorModel
{
    /// <summary>
    /// High-level error classification code or title.
    /// </summary>
    public required string error { get; set; }

    /// <summary>
    /// User-friendly descriptive error message.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? message { get; set; }

    /// <summary>
    /// Optional structured diagnostic details.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? details { get; set; }
}
