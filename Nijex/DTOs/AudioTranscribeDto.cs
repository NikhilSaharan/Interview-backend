namespace InterviewBackend.Nijex.DTOs;

/// <summary>
/// Data transfer object for audio transcription requests.
/// </summary>
public class AudioTranscribeDto
{
    /// <summary>
    /// Base64-encoded audio byte data.
    /// </summary>
    public string base64_audio { get; set; } = string.Empty;

    /// <summary>
    /// Audio MIME type (e.g., audio/webm, audio/wav, audio/ogg, audio/mp4).
    /// </summary>
    public string mime_type { get; set; } = "audio/wav";

    /// <summary>
    /// Target language (e.g., en-IN for Indian English).
    /// </summary>
    public string language { get; set; } = "en-IN";
}
