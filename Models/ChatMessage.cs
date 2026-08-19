namespace InterviewBackend.Models;

public class ChatSessionMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Role { get; set; } = "user"; // "user" or "model"
    public string Text { get; set; } = string.Empty;
    public string? ImageBase64 { get; set; }
    public string? ImageMimeType { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class DsaSession
{
    public string SessionId { get; set; } = Guid.NewGuid().ToString();
    public string TargetLanguage { get; set; } = "C++";
    public string? ProblemTitle { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;
    public List<ChatSessionMessage> Messages { get; set; } = new();
}
