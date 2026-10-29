using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using InterviewBackend.Infra.Diagnostics.Errors;
using InterviewBackend.Infra.Integrations.Gemini;

namespace InterviewBackend.Nijex;

/// <summary>
/// Domain service responsible for orchestrating AI problem solving, chat stream follow-ups, and session management.
/// </summary>
public partial class NijexService
{
    private readonly GeminiVisionClient _gemini_client;
    private readonly ConcurrentDictionary<string, NijexSessionModel> _sessions = new();

    /// <summary>
    /// Initializes a new instance of the NijexService class.
    /// </summary>
    public NijexService(GeminiVisionClient gemini_client)
    {
        _gemini_client = gemini_client;
    }

    /// <summary>
    /// Streams problem analysis from an uploaded screenshot or text query using Google Interactions API.
    /// </summary>
    public async IAsyncEnumerable<string> StreamProblemAnalysisAsync(
        ProblemAnalyzeDto dto,
        [EnumeratorCancellation] CancellationToken cancellation_token = default)
    {
        // 1. Retrieve or create session
        NijexSessionModel session = _GetOrCreateSession(dto.session_id, dto.target_language ?? "C++");

        // 2. Prepare user prompt and system instruction
        string target_lang = dto.target_language ?? session.target_language;
        session.target_language = target_lang;
        string system_instruction = NijexPromptTemplates.BuildSystemPrompt(
            target_lang,
            dto.additional_instructions,
            documentContext: session.document_context,
            documentName: session.document_name,
            documentType: session.document_type
        );
        string user_query = dto.message ?? dto.additional_instructions ?? "Solve this technical problem or question.";
        string prompt = !string.IsNullOrWhiteSpace(dto.image_base64)
            ? $"Analyze the provided screenshot or code context. User query: {user_query}. Answer strictly according to your system role."
            : user_query;

        // 3. Construct Interactions API input parts
        var input_parts = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "text",
                ["text"] = prompt
            }
        };

        if (!string.IsNullOrWhiteSpace(dto.image_base64))
        {
            string raw_base64 = dto.image_base64;
            if (raw_base64.Contains(","))
            {
                raw_base64 = raw_base64.Substring(raw_base64.IndexOf(",") + 1);
            }

            input_parts.Add(new JsonObject
            {
                ["type"] = "image",
                ["data"] = raw_base64.Trim(),
                ["mime_type"] = "image/jpeg"
            });
        }

        var response_accumulator = new System.Text.StringBuilder();

        // 4. Stream response from Gemini Interactions API
        await foreach (var evt in _gemini_client.StreamInteractionAsync(input_parts, system_instruction, session.last_interaction_id, cancellation_token))
        {
            if (!string.IsNullOrWhiteSpace(evt.InteractionId))
            {
                session.last_interaction_id = evt.InteractionId;
            }

            if (!string.IsNullOrEmpty(evt.Text))
            {
                response_accumulator.Append(evt.Text);
                yield return evt.Text;
            }
        }

        // 5. Append message history to session
        string full_response = response_accumulator.ToString();
        _AppendSessionMessage(session.session_id, "user", prompt, dto.image_base64);
        _AppendSessionMessage(session.session_id, "model", full_response);
    }

    /// <summary>
    /// Streams follow-up chat answers using Google Interactions API with server-side history retention.
    /// Grounded in the session's active document context (Resume or Project specification) if one was uploaded.
    /// </summary>
    public async IAsyncEnumerable<string> StreamChatFollowUpAsync(
        ChatFollowUpDto dto,
        [EnumeratorCancellation] CancellationToken cancellation_token = default)
    {
        // 1. Retrieve active session
        NijexSessionModel session = _GetOrCreateSession(dto.session_id, dto.target_language ?? "C++");

        // 2. Build system prompt grounded in document context if present
        string system_instruction = NijexPromptTemplates.BuildFollowUpPrompt(
            session.target_language,
            dto.message,
            documentContext: session.document_context,
            documentName: session.document_name,
            documentType: session.document_type
        );

        // 3. Check for previous interaction ID
        string? prev_interaction_id = session.last_interaction_id;
        string prompt = dto.message;

        // Fallback: If no server-side interaction ID exists yet, include conversation history context
        if (string.IsNullOrWhiteSpace(prev_interaction_id))
        {
            string context = _BuildConversationContext(session);
            if (!string.IsNullOrWhiteSpace(context))
            {
                prompt = $"{context}\n\n[Candidate]: {dto.message}";
            }
        }

        var input_parts = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "text",
                ["text"] = prompt
            }
        };

        var response_accumulator = new System.Text.StringBuilder();

        // 4. Stream response tokens from Interactions API
        await foreach (var evt in _gemini_client.StreamInteractionAsync(input_parts, system_instruction, prev_interaction_id, cancellation_token))
        {
            if (!string.IsNullOrWhiteSpace(evt.InteractionId))
            {
                session.last_interaction_id = evt.InteractionId;
            }

            if (!string.IsNullOrEmpty(evt.Text))
            {
                response_accumulator.Append(evt.Text);
                yield return evt.Text;
            }
        }

        // 5. Record interaction to session history
        string full_response = response_accumulator.ToString();
        _AppendSessionMessage(session.session_id, "user", dto.message);
        _AppendSessionMessage(session.session_id, "model", full_response);
    }

    /// <summary>
    /// Analyzes an uploaded document (Resume, Project documentation, or System Specification),
    /// stores the context in the session, and streams an authentic, senior-dev initial confirmation via SSE.
    /// </summary>
    public async IAsyncEnumerable<string> StreamDocumentContextAsync(
        DocumentUploadDto dto,
        [EnumeratorCancellation] CancellationToken cancellation_token = default)
    {
        // 1. Retrieve or create session
        NijexSessionModel session = _GetOrCreateSession(dto.session_id, dto.target_language ?? "C++");
        string target_lang = dto.target_language ?? session.target_language;
        session.target_language = target_lang;

        // 2. Detect document type and save metadata
        string doc_type = dto.document_type ?? _DetectDocumentType(dto.file_name, dto.text_content ?? dto.message ?? "");
        session.document_name = dto.file_name;
        session.document_type = doc_type;
        session.document_mime_type = dto.mime_type;

        // If text content was provided directly, store it in document_context
        if (!string.IsNullOrWhiteSpace(dto.text_content))
        {
            session.document_context = dto.text_content;
        }

        // 3. Build specialized document ingestion prompt
        string system_instruction = NijexPromptTemplates.BuildDocumentIngestionPrompt(doc_type, dto.file_name, target_lang);

        string prompt = !string.IsNullOrWhiteSpace(dto.message)
            ? $"Document Name: {dto.file_name}\nCandidate Instructions: {dto.message}\nThoroughly analyze this {doc_type} and anchor it in session context."
            : $"Document Name: {dto.file_name}\nThoroughly analyze this {doc_type} and anchor it in session context.";

        if (!string.IsNullOrWhiteSpace(dto.text_content))
        {
            prompt += $"\n\n--- DOCUMENT CONTENT ({dto.file_name}) ---\n{dto.text_content}\n--- END DOCUMENT CONTENT ---";
        }

        // 4. Construct input parts for Interactions API
        var input_parts = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "text",
                ["text"] = prompt
            }
        };

        if (!string.IsNullOrWhiteSpace(dto.file_base64))
        {
            string raw_base64 = dto.file_base64;
            if (raw_base64.Contains(","))
            {
                raw_base64 = raw_base64.Substring(raw_base64.IndexOf(",") + 1);
            }

            string mime = dto.mime_type ?? "image/jpeg";
            string part_type = mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ? "image" : "document";

            input_parts.Add(new JsonObject
            {
                ["type"] = part_type,
                ["data"] = raw_base64.Trim(),
                ["mime_type"] = mime
            });
        }

        var response_accumulator = new System.Text.StringBuilder();

        // 5. Stream initial breakdown from Gemini Interactions API
        await foreach (var evt in _gemini_client.StreamInteractionAsync(input_parts, system_instruction, session.last_interaction_id, cancellation_token))
        {
            if (!string.IsNullOrWhiteSpace(evt.InteractionId))
            {
                session.last_interaction_id = evt.InteractionId;
            }

            if (!string.IsNullOrEmpty(evt.Text))
            {
                response_accumulator.Append(evt.Text);
                yield return evt.Text;
            }
        }

        string full_response = response_accumulator.ToString();

        // If raw text was not provided (e.g. was binary PDF or image), use the AI's detailed extracted breakdown as the document context
        if (string.IsNullOrWhiteSpace(session.document_context))
        {
            session.document_context = $"[Document Name: {dto.file_name} | Type: {doc_type}]\n{full_response}";
        }

        // 6. Record interaction in session messages
        _AppendSessionMessage(session.session_id, "user", $"Uploaded Document: {dto.file_name} ({doc_type})");
        _AppendSessionMessage(session.session_id, "model", full_response);
    }

    /// <summary>
    /// Retrieves all active sessions ordered by recent activity.
    /// </summary>
    public IEnumerable<NijexSessionModel> GetAllSessions()
    {
        var session_list = _sessions.Values.OrderByDescending(s => s.last_updated_at).ToList();
        return session_list;
    }

    /// <summary>
    /// Retrieves details of a specific session by ID.
    /// </summary>
    public NijexSessionModel GetSessionById(string sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            throw new NijexUnprocessableRequestException($"Session with ID '{sessionId}' was not found.");
        }

        return session;
    }

    /// <summary>
    /// Deletes a session by ID.
    /// </summary>
    public bool DeleteSession(string sessionId)
    {
        bool was_deleted = _sessions.TryRemove(sessionId, out _);
        return was_deleted;
    }

    /// <summary>
    /// Ensures a session exists with the specified ID or creates a new one.
    /// </summary>
    public NijexSessionModel EnsureSession(string? sessionId, string defaultLanguage)
    {
        return _GetOrCreateSession(sessionId, defaultLanguage);
    }

    private NijexSessionModel _GetOrCreateSession(string? sessionId, string defaultLanguage)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || !_sessions.TryGetValue(sessionId, out var session))
        {
            string new_id = string.IsNullOrWhiteSpace(sessionId) ? Guid.NewGuid().ToString() : sessionId;
            session = new NijexSessionModel
            {
                session_id = new_id,
                target_language = defaultLanguage,
                created_at = DateTime.UtcNow,
                last_updated_at = DateTime.UtcNow
            };
            _sessions[new_id] = session;
        }

        return session;
    }

    private void _AppendSessionMessage(string sessionId, string role, string text, string? imageBase64 = null)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.messages.Add(new NijexMessageModel
            {
                role = role,
                text = text,
                image_base64 = imageBase64,
                timestamp = DateTime.UtcNow
            });
            session.last_updated_at = DateTime.UtcNow;
        }
    }

    private static string _BuildConversationContext(NijexSessionModel session)
    {
        if (session.messages.Count == 0)
        {
            string empty = string.Empty;
            return empty;
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Conversation History so far:");

        foreach (var msg in session.messages)
        {
            string sender = msg.role == "user" ? "Candidate" : "Nijex";
            sb.AppendLine($"[{sender}]: {msg.text}");
        }

        string context = sb.ToString();
        return context;
    }

    private static string _DetectDocumentType(string fileName, string text)
    {
        string combined = $"{fileName} {text}".ToLowerInvariant();
        if (combined.Contains("resume") || combined.Contains("cv") || combined.Contains("curriculum") || combined.Contains("biodata") || combined.Contains("experience") || combined.Contains("education"))
        {
            return "resume";
        }

        if (combined.Contains("project") || combined.Contains("architecture") || combined.Contains("system design") || combined.Contains("readme") || combined.Contains("tech spec") || combined.Contains("specification") || combined.Contains("workflow") || combined.Contains("pipeline"))
        {
            return "project";
        }

        return "document";
    }
}
