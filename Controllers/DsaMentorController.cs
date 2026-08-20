using System.Text;
using System.Text.Json;
using InterviewBackend.Models;
using InterviewBackend.Models.DTOs;
using InterviewBackend.Services;
using Microsoft.AspNetCore.Mvc;

namespace InterviewBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Route("api/dsa")]
public class DsaMentorController : ControllerBase
{
    private readonly IGeminiVisionService _geminiService;
    private readonly ISessionMemoryService _sessionService;
    private readonly IStealthWindowManager _stealthManager;
    private readonly ILogger<DsaMentorController> _logger;

    public DsaMentorController(
        IGeminiVisionService geminiService,
        ISessionMemoryService sessionService,
        IStealthWindowManager stealthManager,
        ILogger<DsaMentorController> logger)
    {
        _geminiService = geminiService;
        _sessionService = sessionService;
        _stealthManager = stealthManager;
        _logger = logger;
    }

    [HttpGet("health")]
    public ActionResult<HealthStatusResponse> GetHealth()
    {
        return Ok(new HealthStatusResponse
        {
            Status = "Online",
            IsApiKeyConfigured = _geminiService.IsApiKeyConfigured(),
            Model = _geminiService.GetCurrentModel(),
            ServerTime = DateTime.UtcNow
        });
    }

    [HttpPost("launch-stealth")]
    public IActionResult LaunchStealthWindow()
    {
        var launched = _stealthManager.LaunchStealthWindow();
        return Ok(new 
        { 
            success = launched, 
            message = "Stealth Window launched with WDA_EXCLUDEFROMCAPTURE. It is 100% invisible to Zoom, Teams, Google Meet, OBS, and screen sharing." 
        });
    }

    [HttpGet("stealth-status")]
    public IActionResult GetStealthStatus()
    {
        return Ok(new { isOpen = _stealthManager.IsStealthWindowOpen() });
    }

    [HttpPost("analyze-stream")]
    public async Task AnalyzeProblemStream([FromBody] AnalyzeProblemRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ImageBase64))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsync("Image is required for problem analysis.", cancellationToken);
            return;
        }

        var session = _sessionService.GetOrCreateSession(request.SessionId, request.TargetLanguage);
        session.TargetLanguage = request.TargetLanguage;

        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Connection = "keep-alive";

        var fullResponseBuilder = new StringBuilder();

        // Send initial metadata event with sessionId
        var initMeta = JsonSerializer.Serialize(new { sessionId = session.SessionId, targetLanguage = session.TargetLanguage });
        await Response.WriteAsync($"event: init\ndata: {initMeta}\n\n", cancellationToken);
        await Response.Body.FlushAsync(cancellationToken);

        try
        {
            await foreach (var chunk in _geminiService.StreamAnalyzeProblemAsync(
                request.TargetLanguage,
                request.ImageBase64,
                request.AdditionalInstructions,
                cancellationToken))
            {
                fullResponseBuilder.Append(chunk);

                var data = JsonSerializer.Serialize(new { chunk });
                await Response.WriteAsync($"data: {data}\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }

            // Save conversation state
            _sessionService.AddMessage(session.SessionId, new ChatSessionMessage
            {
                Role = "user",
                Text = string.IsNullOrWhiteSpace(request.AdditionalInstructions)
                    ? $"[Problem Screenshot Submitted in {request.TargetLanguage}]"
                    : $"[Problem Screenshot Submitted in {request.TargetLanguage}] Note: {request.AdditionalInstructions}",
                ImageBase64 = request.ImageBase64
            });

            _sessionService.AddMessage(session.SessionId, new ChatSessionMessage
            {
                Role = "model",
                Text = fullResponseBuilder.ToString()
            });

            // Signal stream completion
            await Response.WriteAsync("event: done\ndata: {}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Streaming request was cancelled by client.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while streaming problem analysis");
            var err = JsonSerializer.Serialize(new { error = ex.Message });
            await Response.WriteAsync($"event: error\ndata: {err}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }
    }

    [HttpPost("chat-followup-stream")]
    public async Task ChatFollowUpStream([FromBody] ChatFollowUpRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsync("Message is required.", cancellationToken);
            return;
        }

        // Auto-create or resume session gracefully
        var session = _sessionService.GetOrCreateSession(request.SessionId, request.TargetLanguage ?? "C#");
        if (!string.IsNullOrWhiteSpace(request.TargetLanguage))
        {
            session.TargetLanguage = request.TargetLanguage;
        }

        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Connection = "keep-alive";

        var fullResponseBuilder = new StringBuilder();

        // Send metadata event with sessionId so client stores it
        var initMeta = JsonSerializer.Serialize(new { sessionId = session.SessionId, targetLanguage = session.TargetLanguage });
        await Response.WriteAsync($"event: init\ndata: {initMeta}\n\n", cancellationToken);
        await Response.Body.FlushAsync(cancellationToken);

        try
        {
            await foreach (var chunk in _geminiService.StreamChatFollowUpAsync(
                session,
                request.Message,
                session.TargetLanguage,
                cancellationToken))
            {
                fullResponseBuilder.Append(chunk);

                var data = JsonSerializer.Serialize(new { chunk });
                await Response.WriteAsync($"data: {data}\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }

            // Record to conversation history
            _sessionService.AddMessage(session.SessionId, new ChatSessionMessage
            {
                Role = "user",
                Text = request.Message
            });

            _sessionService.AddMessage(session.SessionId, new ChatSessionMessage
            {
                Role = "model",
                Text = fullResponseBuilder.ToString()
            });

            await Response.WriteAsync("event: done\ndata: {}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Follow-up streaming was cancelled by client.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during follow-up stream");
            var err = JsonSerializer.Serialize(new { error = ex.Message });
            await Response.WriteAsync($"event: error\ndata: {err}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }
    }

    [HttpGet("sessions")]
    public ActionResult<IEnumerable<DsaSession>> GetSessions()
    {
        return Ok(_sessionService.GetAllSessions());
    }

    [HttpGet("sessions/{sessionId}")]
    public ActionResult<DsaSession> GetSession(string sessionId)
    {
        var session = _sessionService.GetSession(sessionId);
        if (session == null)
        {
            return NotFound(new { message = "Session not found" });
        }
        return Ok(session);
    }

    [HttpDelete("sessions/{sessionId}")]
    public IActionResult DeleteSession(string sessionId)
    {
        var deleted = _sessionService.DeleteSession(sessionId);
        if (!deleted)
        {
            return NotFound(new { message = "Session not found" });
        }
        return NoContent();
    }
}
