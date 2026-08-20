using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewBackend.Models;
using InterviewBackend.Prompts;
using Microsoft.Extensions.Options;

namespace InterviewBackend.Services;

public class GeminiVisionService : IGeminiVisionService
{
    private readonly HttpClient _httpClient;
    private readonly GeminiSettings _settings;
    private readonly ILogger<GeminiVisionService> _logger;

    public GeminiVisionService(
        HttpClient httpClient,
        IOptions<GeminiSettings> settings,
        ILogger<GeminiVisionService> logger,
        IConfiguration configuration)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;

        // Check all environment variable and configuration variations
        var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY")
                     ?? Environment.GetEnvironmentVariable("Gemini__ApiKey")
                     ?? Environment.GetEnvironmentVariable("GEMINI__API_KEY")
                     ?? Environment.GetEnvironmentVariable("Gemini_ApiKey")
                     ?? configuration["Gemini:ApiKey"]
                     ?? configuration["Gemini__ApiKey"]
                     ?? configuration["GEMINI_API_KEY"]
                     ?? _settings.ApiKey;

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            _settings.ApiKey = apiKey.Trim();
        }

        var modelEnv = Environment.GetEnvironmentVariable("GEMINI_MODEL")
                       ?? Environment.GetEnvironmentVariable("Gemini__Model")
                       ?? configuration["Gemini:Model"]
                       ?? configuration["Gemini__Model"];

        if (!string.IsNullOrWhiteSpace(modelEnv))
        {
            _settings.Model = modelEnv.Trim();
        }
    }

    public bool IsApiKeyConfigured()
    {
        return !string.IsNullOrWhiteSpace(_settings.ApiKey) && !_settings.ApiKey.Contains("YOUR_GEMINI_API_KEY_HERE");
    }

    public string GetCurrentModel()
    {
        return _settings.Model;
    }

    public async Task<string> AnalyzeProblemAsync(
        string targetLanguage,
        string imageBase64,
        string? additionalInstructions,
        CancellationToken cancellationToken = default)
    {
        var sb = new StringBuilder();
        await foreach (var chunk in StreamAnalyzeProblemAsync(targetLanguage, imageBase64, additionalInstructions, cancellationToken))
        {
            sb.Append(chunk);
        }
        return sb.ToString();
    }

    public async IAsyncEnumerable<string> StreamAnalyzeProblemAsync(
        string targetLanguage,
        string imageBase64,
        string? additionalInstructions,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!IsApiKeyConfigured())
        {
            yield return "⚠️ **Gemini API Key is not configured.**\nPlease set your `GEMINI_API_KEY` in `appsettings.json` or as an environment variable to analyze coding screenshots.";
            yield break;
        }

        var (mimeType, cleanBase64) = ParseImageBase64(imageBase64);
        var systemPrompt = DsaPromptTemplates.BuildSystemPrompt(targetLanguage, additionalInstructions);

        var payload = new JsonObject
        {
            ["contents"] = new JsonArray
            {
                new JsonObject
                {
                    ["role"] = "user",
                    ["parts"] = new JsonArray
                    {
                        new JsonObject { ["text"] = systemPrompt },
                        new JsonObject
                        {
                            ["inline_data"] = new JsonObject
                            {
                                ["mime_type"] = mimeType,
                                ["data"] = cleanBase64
                            }
                        }
                    }
                }
            },
            ["generationConfig"] = new JsonObject
            {
                ["temperature"] = _settings.Temperature,
                ["maxOutputTokens"] = 8192
            }
        };

        var endpoint = $"{_settings.BaseUrl.TrimEnd('/')}/{_settings.Model}:streamGenerateContent?alt=sse&key={_settings.ApiKey}";

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
        };

        HttpResponseMessage? response = null;
        string? connectionErrorMessage = null;

        try
        {
            response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to Gemini API");
            connectionErrorMessage = $"⚠️ **Connection Error**: Failed to reach Gemini API endpoint. Details: {ex.Message}";
        }

        if (connectionErrorMessage != null)
        {
            yield return connectionErrorMessage;
            yield break;
        }

        if (response == null || !response.IsSuccessStatusCode)
        {
            var errContent = response != null ? await response.Content.ReadAsStringAsync(cancellationToken) : "No response";
            _logger.LogError("Gemini API error {StatusCode}: {Error}", response?.StatusCode, errContent);
            yield return $"⚠️ **Gemini API Error ({response?.StatusCode})**: {ExtractErrorMessage(errContent)}";
            yield break;
        }

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);

        while (!cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line == null) break;
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (line.StartsWith("data: "))
            {
                var jsonStr = line.Substring("data: ".Length).Trim();
                if (jsonStr == "[DONE]") break;

                var textChunk = ExtractTextFromChunk(jsonStr);
                if (!string.IsNullOrEmpty(textChunk))
                {
                    yield return textChunk;
                }
            }
        }
    }

    public async IAsyncEnumerable<string> StreamChatFollowUpAsync(
        DsaSession session,
        string followUpMessage,
        string? targetLanguage,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!IsApiKeyConfigured())
        {
            yield return "⚠️ **Gemini API Key is not configured.**\nPlease set your `GEMINI_API_KEY` to continue the mentorship conversation.";
            yield break;
        }

        var activeLanguage = !string.IsNullOrWhiteSpace(targetLanguage) ? targetLanguage : session.TargetLanguage;
        var followUpPrompt = DsaPromptTemplates.BuildFollowUpPrompt(activeLanguage, followUpMessage);

        var contentsArray = new JsonArray();

        // Include conversation history
        foreach (var msg in session.Messages)
        {
            var partsArray = new JsonArray();
            if (!string.IsNullOrEmpty(msg.Text))
            {
                partsArray.Add(new JsonObject { ["text"] = msg.Text });
            }

            if (!string.IsNullOrEmpty(msg.ImageBase64))
            {
                var (mime, cleanImg) = ParseImageBase64(msg.ImageBase64);
                partsArray.Add(new JsonObject
                {
                    ["inline_data"] = new JsonObject
                    {
                        ["mime_type"] = mime,
                        ["data"] = cleanImg
                    }
                });
            }

            contentsArray.Add(new JsonObject
            {
                ["role"] = msg.Role == "user" ? "user" : "model",
                ["parts"] = partsArray
            });
        }

        // Append current follow-up question
        contentsArray.Add(new JsonObject
        {
            ["role"] = "user",
            ["parts"] = new JsonArray
            {
                new JsonObject { ["text"] = followUpPrompt }
            }
        });

        var payload = new JsonObject
        {
            ["contents"] = contentsArray,
            ["generationConfig"] = new JsonObject
            {
                ["temperature"] = _settings.Temperature,
                ["maxOutputTokens"] = 8192
            }
        };

        var endpoint = $"{_settings.BaseUrl.TrimEnd('/')}/{_settings.Model}:streamGenerateContent?alt=sse&key={_settings.ApiKey}";

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
        };

        HttpResponseMessage? response = null;
        string? connectionErrorMessage = null;

        try
        {
            response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to Gemini API for follow-up");
            connectionErrorMessage = $"⚠️ **Connection Error**: {ex.Message}";
        }

        if (connectionErrorMessage != null)
        {
            yield return connectionErrorMessage;
            yield break;
        }

        if (response == null || !response.IsSuccessStatusCode)
        {
            var errContent = response != null ? await response.Content.ReadAsStringAsync(cancellationToken) : "No response";
            _logger.LogError("Gemini API follow-up error {StatusCode}: {Error}", response?.StatusCode, errContent);
            yield return $"⚠️ **Gemini API Error ({response?.StatusCode})**: {ExtractErrorMessage(errContent)}";
            yield break;
        }

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);

        while (!cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line == null) break;
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (line.StartsWith("data: "))
            {
                var jsonStr = line.Substring("data: ".Length).Trim();
                if (jsonStr == "[DONE]") break;

                var textChunk = ExtractTextFromChunk(jsonStr);
                if (!string.IsNullOrEmpty(textChunk))
                {
                    yield return textChunk;
                }
            }
        }
    }

    private static (string mimeType, string cleanBase64) ParseImageBase64(string rawData)
    {
        if (string.IsNullOrWhiteSpace(rawData))
        {
            return ("image/png", string.Empty);
        }

        var trimmed = rawData.Trim();
        if (trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            var commaIndex = trimmed.IndexOf(',');
            if (commaIndex != -1)
            {
                var header = trimmed.Substring(0, commaIndex);
                var base64Part = trimmed.Substring(commaIndex + 1);

                var semiIndex = header.IndexOf(';');
                var mime = semiIndex != -1 ? header.Substring(5, semiIndex - 5) : "image/png";
                return (mime, base64Part);
            }
        }

        return ("image/png", trimmed);
    }

    private static string? ExtractTextFromChunk(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
            {
                var firstCandidate = candidates[0];
                if (firstCandidate.TryGetProperty("content", out var content) &&
                    content.TryGetProperty("parts", out var parts) &&
                    parts.GetArrayLength() > 0)
                {
                    var firstPart = parts[0];
                    if (firstPart.TryGetProperty("text", out var textEl))
                    {
                        return textEl.GetString();
                    }
                }
            }
        }
        catch
        {
            // Ignore malformed partial chunks in stream
        }

        return null;
    }

    private static string ExtractErrorMessage(string errorJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(errorJson);
            if (doc.RootElement.TryGetProperty("error", out var errorEl) &&
                errorEl.TryGetProperty("message", out var msgEl))
            {
                return msgEl.GetString() ?? errorJson;
            }
        }
        catch
        {
            // fallback
        }
        return errorJson;
    }
}
