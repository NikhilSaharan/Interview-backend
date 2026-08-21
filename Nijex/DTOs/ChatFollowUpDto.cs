namespace InterviewBackend.Nijex;

/// <summary>
/// DTO contract for sending a conversational follow-up query.
/// </summary>
public partial class ChatFollowUpDto
{
    /// <summary>
    /// User query or follow-up question.
    /// </summary>
    public required string message { get; set; }

    /// <summary>
    /// Optional session identifier to maintain conversation memory.
    /// </summary>
    public string? session_id { get; set; }

    /// <summary>
    /// Optional target language override.
    /// </summary>
    public string? target_language { get; set; }
}
