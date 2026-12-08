
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using InterviewBackend.Infra.Integrations.Gemini;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace InterviewBackend.Nijex;

/// <summary>
/// Controller for AI problem solving, chat stream follow-ups, and session management.
/// </summary>
[ApiController]
[Route("nijex/chat")]
public class NijexController(NijexService nijex_service, GeminiVisionClient gemini_client) : ControllerBase
{
    /// <summary>
    /// Health check endpoint for Nijex AI.
    /// </summary>
    [HttpGet("health")]
    public IResult GetHealth()
    {
        return TypedResults.Ok(new
        {
            status = "online",
            isApiKeyConfigured = gemini_client.IsApiKeyConfigured(),
            model = gemini_client.GetModelName()
        });
    }

    private async Task _StreamSseAsync(
        IAsyncEnumerable<string> token_stream,
        object init_payload,
        Func<object> build_done_payload,
        CancellationToken cancellation_token)
    {
        bool init_sent = false;
        try
        {
            await foreach (var chunk in token_stream.WithCancellation(cancellation_token))
            {
                if (!init_sent)
                {
                    Response.Headers.Append("Content-Type", "text/event-stream");
                    Response.Headers.Append("Cache-Control", "no-cache");
                    Response.Headers.Append("Connection", "keep-alive");
                    Response.Headers.Append("X-Accel-Buffering", "no");

                    var responseBodyFeature = HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>();
                    responseBodyFeature?.DisableBuffering();

                    string init_json = JsonSerializer.Serialize(init_payload);
                    await Response.WriteAsync($"event: init\ndata: {init_json}\n\n", cancellation_token);
                    init_sent = true;
                }

                string payload = JsonSerializer.Serialize(new { chunk });
                await Response.WriteAsync($"data: {payload}\n\n", cancellation_token);
                await Response.Body.FlushAsync(cancellation_token);
            }

            if (init_sent)
            {
                string done_json = JsonSerializer.Serialize(build_done_payload());
                await Response.WriteAsync($"event: done\ndata: {done_json}\n\n", cancellation_token);
                await Response.Body.FlushAsync(cancellation_token);
            }
        }
        catch (Exception ex) when (init_sent && ex is not OperationCanceledException)
        {
            string err_json = JsonSerializer.Serialize(new { error = ex.Message });
            await Response.WriteAsync($"event: error\ndata: {err_json}\n\n", CancellationToken.None);
            await Response.Body.FlushAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Analyzes a problem screenshot and streams the AI solution via Server-Sent Events (SSE).
    /// </summary>
    [HttpPost("analyze-stream")]
    public async Task StreamAnalyzeProblem(ProblemAnalyzeDto dto, CancellationToken cancellation_token)
    {
        var session = nijex_service.EnsureSession(dto.session_id, dto.target_language ?? "C++");
        dto.session_id = session.session_id;

        await _StreamSseAsync(
            nijex_service.StreamProblemAnalysisAsync(dto, cancellation_token),
            new { sessionId = session.session_id },
            () => new { complete = true },
            cancellation_token
        );
    }

    /// <summary>
    /// Streams follow-up chat responses with conversation memory via Server-Sent Events (SSE).
    /// </summary>
    [HttpPost("followup-stream")]
    public async Task StreamChatFollowUp(ChatFollowUpDto dto, CancellationToken cancellation_token)
    {
        var session = nijex_service.EnsureSession(dto.session_id, dto.target_language ?? "C++");
        dto.session_id = session.session_id;

        await _StreamSseAsync(
            nijex_service.StreamChatFollowUpAsync(dto, cancellation_token),
            new { sessionId = session.session_id },
            () => new { complete = true },
            cancellation_token
        );
    }

    /// <summary>
    /// Analyzes an uploaded resume, project document, or tech spec, anchors it in the session, and streams an acknowledgment via SSE.
    /// </summary>
    [HttpPost("upload-context-stream")]
    public async Task StreamUploadContext(DocumentUploadDto dto, CancellationToken cancellation_token)
    {
        var session = nijex_service.EnsureSession(dto.session_id, dto.target_language ?? "C++");
        dto.session_id = session.session_id;

        await _StreamSseAsync(
            nijex_service.StreamDocumentContextAsync(dto, cancellation_token),
            new { sessionId = session.session_id, fileName = dto.file_name, documentType = session.document_type },
            () => new { complete = true, documentName = session.document_name, documentType = session.document_type },
            cancellation_token
        );
    }

    /// <summary>
    /// Retrieves all active chat sessions.
    /// </summary>
    [HttpGet("sessions")]
    public IResult GetSessions()
    {
        var sessions = nijex_service.GetAllSessions();
        return TypedResults.Ok(sessions);
    }

    /// <summary>
    /// Retrieves details of a single session by ID.
    /// </summary>
    [HttpGet("sessions/{session_id}")]
    public IResult GetSession(string session_id)
    {
        var session = nijex_service.GetSessionById(session_id);
        return TypedResults.Ok(session);
    }

    /// <summary>
    /// Deletes a session by ID.
    /// </summary>
    [HttpDelete("sessions/{session_id}")]
    public IResult DeleteSession(string session_id)
    {
        bool was_deleted = nijex_service.DeleteSession(session_id);
        return was_deleted ? TypedResults.NoContent() : TypedResults.NotFound();
    }
}
