
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace InterviewBackend.Nijex;

/// <summary>
/// Controller for AI problem solving, chat stream follow-ups, and session management.
/// </summary>
[ApiController]
[Route("nijex/chat")]
public class NijexController(NijexService nijex_service) : ControllerBase
{
    /// <summary>
    /// Analyzes a problem screenshot and streams the AI solution via Server-Sent Events (SSE).
    /// </summary>
    [HttpPost("analyze-stream")]
    public async Task StreamAnalyzeProblem(ProblemAnalyzeDto dto, CancellationToken cancellation_token)
    {
        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");

        await foreach (var chunk in nijex_service.StreamProblemAnalysisAsync(dto, cancellation_token))
        {
            string payload = JsonSerializer.Serialize(new { chunk });
            await Response.WriteAsync($"data: {payload}\n\n", cancellation_token);
            await Response.Body.FlushAsync(cancellation_token);
        }

        string done_payload = JsonSerializer.Serialize(new { complete = true });
        await Response.WriteAsync($"data: {done_payload}\n\n", cancellation_token);
        await Response.Body.FlushAsync(cancellation_token);
    }

    /// <summary>
    /// Streams follow-up chat responses with conversation memory via Server-Sent Events (SSE).
    /// </summary>
    [HttpPost("followup-stream")]
    public async Task StreamChatFollowUp(ChatFollowUpDto dto, CancellationToken cancellation_token)
    {
        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");

        await foreach (var chunk in nijex_service.StreamChatFollowUpAsync(dto, cancellation_token))
        {
            string payload = JsonSerializer.Serialize(new { chunk });
            await Response.WriteAsync($"data: {payload}\n\n", cancellation_token);
            await Response.Body.FlushAsync(cancellation_token);
        }

        string done_payload = JsonSerializer.Serialize(new { complete = true });
        await Response.WriteAsync($"data: {done_payload}\n\n", cancellation_token);
        await Response.Body.FlushAsync(cancellation_token);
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
