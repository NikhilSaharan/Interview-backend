using System;

namespace InterviewBackend.Nijex;

/// <summary>
/// Domain model representing a single message within a conversation session.
/// </summary>
public class NijexMessageModel
{
    /// <summary>
    /// Unique identifier for the message.
    /// </summary>
    public string id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Message sender role (e.g. "user" or "model").
    /// </summary>
    public string role { get; set; } = "user";

    /// <summary>
    /// Text content of the message.
    /// </summary>
    public string text { get; set; } = string.Empty;

    /// <summary>
    /// Optional Base64 screenshot attached to the message.
    /// </summary>
    public string? image_base64 { get; set; }

    /// <summary>
    /// Timestamp when the message was recorded.
    /// </summary>
    public DateTime timestamp { get; set; } = DateTime.UtcNow;
}
