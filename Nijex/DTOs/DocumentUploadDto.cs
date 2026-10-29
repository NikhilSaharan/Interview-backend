namespace InterviewBackend.Nijex;

/// <summary>
/// DTO contract for uploading a Resume, Project description, or technical document to ground the session context.
/// Supports any file extension: PDF, MD, TXT, JSON, CSV, Images, etc.
/// </summary>
public partial class DocumentUploadDto
{
    /// <summary>
    /// File name of the uploaded document (e.g. "Nikhil_Resume.pdf", "ECommerce_Arch.md").
    /// </summary>
    public required string file_name { get; set; }

    /// <summary>
    /// Optional MIME type (e.g. "application/pdf", "image/png", "text/markdown", "text/plain").
    /// </summary>
    public string? mime_type { get; set; }

    /// <summary>
    /// Optional text content (for markdown, text, code, json files).
    /// </summary>
    public string? text_content { get; set; }

    /// <summary>
    /// Optional Base64 file data (for PDFs, images, or binary documents).
    /// </summary>
    public string? file_base64 { get; set; }

    /// <summary>
    /// Optional explicit document type ("resume", "project", or "general_doc").
    /// </summary>
    public string? document_type { get; set; }

    /// <summary>
    /// Optional session identifier to bind this document to.
    /// </summary>
    public string? session_id { get; set; }

    /// <summary>
    /// Optional target language override.
    /// </summary>
    public string? target_language { get; set; }

    /// <summary>
    /// Optional extra prompt or instructions from the user.
    /// </summary>
    public string? message { get; set; }
}
