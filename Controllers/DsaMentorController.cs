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
    private readonly IDeviceRegistryService _deviceService;
    private readonly ILogger<DsaMentorController> _logger;

    public DsaMentorController(
        IGeminiVisionService geminiService,
        ISessionMemoryService sessionService,
        IStealthWindowManager stealthManager,
        IDeviceRegistryService deviceService,
        ILogger<DsaMentorController> logger)
    {
        _geminiService = geminiService;
        _sessionService = sessionService;
        _stealthManager = stealthManager;
        _deviceService = deviceService;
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

    // =========================================================================
    // Device Management & Remote Access Control Endpoints
    // =========================================================================

    [HttpPost("devices/register")]
    public ActionResult<RegisteredDevice> RegisterDevice([FromBody] RegisterDeviceRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DeviceId))
        {
            return BadRequest(new { error = "DeviceId is required." });
        }
        var device = _deviceService.RegisterOrUpdate(request);
        return Ok(device);
    }

    [HttpGet("devices/check")]
    public IActionResult CheckDeviceStatus([FromQuery] string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return BadRequest(new { error = "DeviceId is required." });
        }
        var (isAllowed, isRevoked, reason) = _deviceService.CheckDeviceStatus(deviceId);
        return Ok(new { isAllowed, isRevoked, reason });
    }

    [HttpGet("devices/admin-list")]
    public IActionResult GetAdminDeviceList([FromQuery] string pin)
    {
        if (!_deviceService.ValidateAdminPin(pin))
        {
            return Unauthorized(new { error = "Invalid Master PIN!" });
        }
        var devices = _deviceService.GetAllDevices();
        return Ok(devices);
    }

    [HttpPost("devices/admin-toggle-access")]
    public IActionResult ToggleDeviceAccess([FromBody] ToggleDeviceAccessRequest request)
    {
        if (!_deviceService.ValidateAdminPin(request.Pin))
        {
            return Unauthorized(new { error = "Invalid Master PIN!" });
        }
        var success = _deviceService.ToggleDeviceRevocation(request.DeviceId, request.IsRevoked, request.Reason);
        if (!success)
        {
            return NotFound(new { error = "Device not found." });
        }
        return Ok(new { success = true, deviceId = request.DeviceId, isRevoked = request.IsRevoked });
    }

    // =========================================================================
    // Streaming Problem Analysis via Server-Sent Events (SSE)
    // =========================================================================

    [HttpPost("analyze-stream")]
    public async Task StreamAnalyzeProblem([FromBody] AnalyzeProblemRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");

        if (!_geminiService.IsApiKeyConfigured())
        {
            var err = JsonSerializer.Serialize(new { error = "Gemini API Key is not configured. Please set your GEMINI_API_KEY in appsettings.json or as an environment variable to analyze coding screenshots." });
            await Response.WriteAsync($"event: error\ndata: {err}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
            return;
        }

        var session = _sessionService.GetOrCreateSession(request.SessionId, request.TargetLanguage);
        session.TargetLanguage = request.TargetLanguage;

        // Send initialization event
        var initPayload = JsonSerializer.Serialize(new
        {
            sessionId = session.SessionId,
            language = session.TargetLanguage,
            model = _geminiService.GetCurrentModel()
        });
        await Response.WriteAsync($"event: init\ndata: {initPayload}\n\n", cancellationToken);
        await Response.Body.FlushAsync(cancellationToken);

        var responseAccumulator = new StringBuilder();

        try
        {
            await foreach (var chunk in _geminiService.StreamAnalyzeProblemAsync(
                request.TargetLanguage,
                request.ImageBase64,
                request.AdditionalInstructions,
                cancellationToken))
            {
                responseAccumulator.Append(chunk);
                var chunkPayload = JsonSerializer.Serialize(new { chunk });
                await Response.WriteAsync($"event: chunk\ndata: {chunkPayload}\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }

            // Save completed interaction to memory
            var fullResponse = responseAccumulator.ToString();
            _sessionService.AddMessage(session.SessionId, new ChatSessionMessage
            {
                Role = "user",
                Text = string.IsNullOrWhiteSpace(request.AdditionalInstructions) ? "[Screenshot Analysis]" : request.AdditionalInstructions,
                ImageBase64 = request.ImageBase64
            });
            _sessionService.AddMessage(session.SessionId, new ChatSessionMessage
            {
                Role = "model",
                Text = fullResponse
            });

            // Send done event
            var donePayload = JsonSerializer.Serialize(new { sessionId = session.SessionId, complete = true });
            await Response.WriteAsync($"event: done\ndata: {donePayload}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Streaming was cancelled by client.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during problem analysis stream");
            var err = JsonSerializer.Serialize(new { error = ex.Message });
            await Response.WriteAsync($"event: error\ndata: {err}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }
    }

    [HttpPost("chat-followup-stream")]
    public async Task StreamChatFollowUp([FromBody] ChatFollowUpRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");

        if (!_geminiService.IsApiKeyConfigured())
        {
            var err = JsonSerializer.Serialize(new { error = "Gemini API Key is not configured." });
            await Response.WriteAsync($"event: error\ndata: {err}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
            return;
        }

        var session = _sessionService.GetSession(request.SessionId ?? string.Empty) 
                      ?? _sessionService.GetOrCreateSession(request.SessionId, request.TargetLanguage ?? "C++");

        var responseAccumulator = new StringBuilder();

        try
        {
            await foreach (var chunk in _geminiService.StreamChatFollowUpAsync(
                session,
                request.Message,
                request.TargetLanguage,
                cancellationToken))
            {
                responseAccumulator.Append(chunk);
                var chunkPayload = JsonSerializer.Serialize(new { chunk });
                await Response.WriteAsync($"event: chunk\ndata: {chunkPayload}\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }

            var fullResponse = responseAccumulator.ToString();
            _sessionService.AddMessage(session.SessionId, new ChatSessionMessage
            {
                Role = "user",
                Text = request.Message
            });
            _sessionService.AddMessage(session.SessionId, new ChatSessionMessage
            {
                Role = "model",
                Text = fullResponse
            });

            var donePayload = JsonSerializer.Serialize(new { sessionId = session.SessionId, complete = true });
            await Response.WriteAsync($"event: done\ndata: {donePayload}\n\n", cancellationToken);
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
