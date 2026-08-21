namespace InterviewBackend.Nijex;

/// <summary>
/// DTO contract for requesting problem analysis from an uploaded screenshot or text query.
/// </summary>
public partial class ProblemAnalyzeDto
{
    /// <summary>
    /// Optional Base64-encoded image data of the coding problem.
    /// </summary>
    public string? image_base64 { get; set; }

    /// <summary>
    /// Optional direct text query or problem statement.
    /// </summary>
    public string? message { get; set; }

    /// <summary>
    /// Optional existing session ID to append this analysis to.
    /// </summary>
    public string? session_id { get; set; }

    /// <summary>
    /// Target programming language for the generated code.
    /// </summary>
    public string? target_language { get; set; }

    /// <summary>
    /// Optional custom instructions for the AI assistant.
    /// </summary>
    public string? additional_instructions { get; set; }
}
