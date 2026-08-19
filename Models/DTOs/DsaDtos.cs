using System.ComponentModel.DataAnnotations;

namespace InterviewBackend.Models.DTOs;

public class AnalyzeProblemRequest
{
    [Required]
    public string TargetLanguage { get; set; } = "C++";

    [Required]
    public string ImageBase64 { get; set; } = string.Empty;

    public string? AdditionalInstructions { get; set; }

    public string? SessionId { get; set; }
}

public class ChatFollowUpRequest
{
    [Required]
    public string SessionId { get; set; } = string.Empty;

    [Required]
    public string Message { get; set; } = string.Empty;

    public string? TargetLanguage { get; set; }
}

public class DsaAnalysisResponse
{
    public string SessionId { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string TargetLanguage { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class HealthStatusResponse
{
    public string Status { get; set; } = "Healthy";
    public bool IsApiKeyConfigured { get; set; }
    public string Model { get; set; } = string.Empty;
    public DateTime ServerTime { get; set; } = DateTime.UtcNow;
}
