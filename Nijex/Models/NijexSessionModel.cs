using System;
using System.Collections.Generic;

namespace InterviewBackend.Nijex;

/// <summary>
/// Domain model representing an interactive AI solving and chat session.
/// </summary>
public class NijexSessionModel
{
    /// <summary>
    /// Unique session identifier.
    /// </summary>
    public string session_id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Target programming language for the solution.
    /// </summary>
    public string target_language { get; set; } = "C++";

    /// <summary>
    /// Optional problem title extracted from the screenshot.
    /// </summary>
    public string? problem_title { get; set; }

    /// <summary>
    /// Session creation timestamp.
    /// </summary>
    public DateTime created_at { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Last interaction timestamp.
    /// </summary>
    public DateTime last_updated_at { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Google Interactions API ID for stateful multi-turn history on Google servers.
    /// </summary>
    public string? last_interaction_id { get; set; }

    /// <summary>
    /// File name of the uploaded resume or project document.
    /// </summary>
    public string? document_name { get; set; }

    /// <summary>
    /// Type of document: "resume" | "project" | "general_doc".
    /// </summary>
    public string? document_type { get; set; }

    /// <summary>
    /// Extracted or analyzed text context of the document.
    /// </summary>
    public string? document_context { get; set; }

    /// <summary>
    /// MIME type of the uploaded document (e.g. application/pdf, text/markdown, image/png).
    /// </summary>
    public string? document_mime_type { get; set; }

    /// <summary>
    /// Chronological list of chat messages within this session.
    /// </summary>
    public List<NijexMessageModel> messages { get; set; } = [];
}
