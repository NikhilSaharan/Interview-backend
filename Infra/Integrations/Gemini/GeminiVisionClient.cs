using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using InterviewBackend.Infra.Configuration;
using InterviewBackend.Infra.Diagnostics.Errors;
using Microsoft.Extensions.Logging;

namespace InterviewBackend.Infra.Integrations.Gemini;

/// <summary>
/// Resilient HTTP client for interacting with Google Gemini Vision AI.
/// </summary>
public class GeminiVisionClient
{
    private const string GEMINI_BASE_URL = "https://generativelanguage.googleapis.com/v1beta/models";
    private readonly HttpClient _http_client;
    private readonly ILogger<GeminiVisionClient> _logger;

    /// <summary>
    /// Initializes a new instance of the GeminiVisionClient.
    /// </summary>
    public GeminiVisionClient(HttpClient http_client, ILogger<GeminiVisionClient> logger)
    {
        _logger = logger;
        _http_client = http_client;
    }

    /// <summary>
    /// Checks whether a valid Gemini API key is configured.
    /// </summary>
    public bool IsApiKeyConfigured()
    {
        string key = AppSettings.values.gemini.api_key;
        bool is_valid = !string.IsNullOrWhiteSpace(key) && !key.Contains("YOUR_GEMINI_API_KEY_HERE");
        return is_valid;
    }

    /// <summary>
    /// Gets the current active Gemini AI model identifier.
    /// </summary>
    public string GetModelName()
    {
        string model_name = AppSettings.values.gemini.model;
        return model_name;
    }

    /// <summary>
    /// Streams tokens from Gemini API given an array of content parts.
    /// </summary>
    public async IAsyncEnumerable<string> StreamContentAsync(
        JsonArray parts,
        string? system_instruction,
        [EnumeratorCancellation] CancellationToken cancellation_token = default)
    {
        if (!IsApiKeyConfigured())
        {
            throw new NijexExternalServiceException("Gemini API Key is not configured. Please set gemini:api_key in appsettings.json or GEMINI_API_KEY environment variable.");
        }

        var config = AppSettings.values.gemini;
        string endpoint = $"{GEMINI_BASE_URL}/{config.model}:streamGenerateContent?alt=sse&key={config.api_key}";

        var request_obj = new JsonObject
        {
            ["contents"] = new JsonArray
            {
                new JsonObject
                {
                    ["role"] = "user",
                    ["parts"] = parts
                }
            },
            ["generationConfig"] = new JsonObject
            {
                ["temperature"] = 0.2,
                ["maxOutputTokens"] = 8192
            }
        };

        if (!string.IsNullOrWhiteSpace(system_instruction))
        {
            request_obj["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["text"] = system_instruction
                    }
                }
            };
        }

        string json_payload = request_obj.ToJsonString();
        using var request_message = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(json_payload, Encoding.UTF8, "application/json")
        };
        request_message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        HttpResponseMessage response;
        try
        {
            response = await _http_client.SendAsync(request_message, HttpCompletionOption.ResponseHeadersRead, cancellation_token);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send request to Gemini API");
            throw new NijexExternalServiceException("Failed to establish connection to Gemini AI service.", ex.Message);
        }

        if (!response.IsSuccessStatusCode)
        {
            string error_body = await response.Content.ReadAsStringAsync(cancellation_token);
            _logger.LogError("Gemini API returned error {StatusCode}: {ErrorBody}", response.StatusCode, error_body);
            throw new NijexExternalServiceException($"Gemini API error (HTTP {(int)response.StatusCode}): {error_body}");
        }

        using var stream = await response.Content.ReadAsStreamAsync(cancellation_token);
        using var reader = new System.IO.StreamReader(stream, Encoding.UTF8);

        while (!cancellation_token.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(cancellation_token);
            if (line == null) break;

            line = line.Trim();
            if (string.IsNullOrEmpty(line) || !line.StartsWith("data: ")) continue;

            string raw_data = line.Substring(6).Trim();
            if (raw_data == "[DONE]") break;

            string? text_chunk = _ExtractTextChunk(raw_data);
            if (!string.IsNullOrEmpty(text_chunk))
            {
                yield return text_chunk;
            }
        }
    }

    private static string? _ExtractTextChunk(string raw_json)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw_json);
            var root = doc.RootElement;

            if (root.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
            {
                var first_candidate = candidates[0];
                if (first_candidate.TryGetProperty("content", out var content) &&
                    content.TryGetProperty("parts", out var parts) && parts.GetArrayLength() > 0)
                {
                    var first_part = parts[0];
                    if (first_part.TryGetProperty("text", out var text_elem))
                    {
                        string chunk = text_elem.GetString() ?? string.Empty;
                        return chunk;
                    }
                }
            }
        }
        catch { }

        return null;
    }
}
