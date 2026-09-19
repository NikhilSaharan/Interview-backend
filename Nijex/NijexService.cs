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
        string system_instruction = NijexPromptTemplates.BuildSystemPrompt(target_lang, dto.additional_instructions);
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
    /// </summary>
    public async IAsyncEnumerable<string> StreamChatFollowUpAsync(
        ChatFollowUpDto dto,
        [EnumeratorCancellation] CancellationToken cancellation_token = default)
    {
        // 1. Retrieve active session
        NijexSessionModel session = _GetOrCreateSession(dto.session_id, dto.target_language ?? "C++");

        // 2. Build system prompt
        string system_instruction = NijexPromptTemplates.BuildFollowUpPrompt(session.target_language, dto.message);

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
}
