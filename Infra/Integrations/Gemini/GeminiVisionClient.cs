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

    private const string INTERACTIONS_URL = "https://generativelanguage.googleapis.com/v1beta/interactions";

    /// <summary>
    /// Streams tokens and interaction metadata from Google Gemini Interactions API with stateful multi-turn support.
    /// </summary>
    public async IAsyncEnumerable<InteractionStreamEvent> StreamInteractionAsync(
        JsonArray input_parts,
        string? system_instruction,
        string? previous_interaction_id = null,
        [EnumeratorCancellation] CancellationToken cancellation_token = default)
    {
        if (!IsApiKeyConfigured())
        {
            throw new NijexExternalServiceException("Gemini API Key is not configured. Please set gemini:api_key in appsettings.json or GEMINI_API_KEY environment variable.");
        }

        var config = AppSettings.values.gemini;
        string endpoint = $"{INTERACTIONS_URL}?key={config.api_key}";

        var request_obj = new JsonObject
        {
            ["model"] = config.model,
            ["input"] = input_parts,
            ["stream"] = true,
            ["store"] = true,
            ["generation_config"] = new JsonObject
            {
                ["max_output_tokens"] = 8192,
                ["thinking_level"] = "minimal"
            }
        };

        if (!string.IsNullOrWhiteSpace(system_instruction))
        {
            request_obj["system_instruction"] = system_instruction;
        }

        if (!string.IsNullOrWhiteSpace(previous_interaction_id))
        {
            request_obj["previous_interaction_id"] = previous_interaction_id;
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
            _logger.LogError(ex, "Failed to send request to Gemini Interactions API");
            throw new NijexExternalServiceException("Failed to establish connection to Gemini AI service.", ex.Message);
        }

        if (!response.IsSuccessStatusCode)
        {
            string error_body = await response.Content.ReadAsStringAsync(cancellation_token);
            _logger.LogError("Gemini Interactions API returned error {StatusCode}: {ErrorBody}", response.StatusCode, error_body);
            throw new NijexExternalServiceException($"Gemini API error (HTTP {(int)response.StatusCode}): {error_body}");
        }

        using var stream = await response.Content.ReadAsStreamAsync(cancellation_token);
        using var reader = new System.IO.StreamReader(stream, Encoding.UTF8);

        while (!cancellation_token.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(cancellation_token);
            if (line == null) break;

            line = line.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            if (!line.StartsWith("data: ")) continue;

            string raw_data = line.Substring(6).Trim();
            if (raw_data == "[DONE]")
            {
                yield return new InteractionStreamEvent { IsComplete = true };
                break;
            }

            InteractionStreamEvent? stream_event = null;
            try
            {
                using var doc = JsonDocument.Parse(raw_data);
                var root = doc.RootElement;

                // Check for error
                if (root.TryGetProperty("error", out var err_elem))
                {
                    string msg = err_elem.TryGetProperty("message", out var m) ? m.GetString() ?? "Gemini API error" : "Gemini API error";
                    throw new NijexExternalServiceException($"Gemini API error: {msg}");
                }

                // Check for interaction id
                string? captured_id = null;
                if (root.TryGetProperty("interaction", out var interaction_elem) && interaction_elem.TryGetProperty("id", out var id_elem))
                {
                    captured_id = id_elem.GetString();
                }
                else if (root.TryGetProperty("interaction_id", out var id_prop))
                {
                    captured_id = id_prop.GetString();
                }

                // Check for text delta
                string? text_chunk = null;
                if (root.TryGetProperty("delta", out var delta_elem) &&
                    delta_elem.TryGetProperty("type", out var type_elem) &&
                    type_elem.GetString() == "text" &&
                    delta_elem.TryGetProperty("text", out var text_elem))
                {
                    text_chunk = text_elem.GetString();
                }

                if (!string.IsNullOrEmpty(text_chunk) || !string.IsNullOrWhiteSpace(captured_id))
                {
                    stream_event = new InteractionStreamEvent
                    {
                        Text = text_chunk,
                        InteractionId = captured_id
                    };
                }
            }
            catch (JsonException) { }

            if (stream_event != null)
            {
                yield return stream_event;
            }
        }
    }

    /// <summary>
    /// Legacy stream content method for backwards compatibility.
    /// </summary>
    public async IAsyncEnumerable<string> StreamContentAsync(
        JsonArray parts,
        string? system_instruction,
        [EnumeratorCancellation] CancellationToken cancellation_token = default)
    {
        // Translate legacy parts into Interactions API input parts
        var input_parts = new JsonArray();
        foreach (var node in parts)
        {
            if (node is JsonObject obj)
            {
                if (obj.ContainsKey("text"))
                {
                    input_parts.Add(new JsonObject
                    {
                        ["type"] = "text",
                        ["text"] = obj["text"]?.ToString() ?? string.Empty
                    });
                }
                else if (obj.ContainsKey("inlineData") && obj["inlineData"] is JsonObject inlineData)
                {
                    input_parts.Add(new JsonObject
                    {
                        ["type"] = "image",
                        ["data"] = inlineData["data"]?.ToString() ?? string.Empty,
                        ["mime_type"] = inlineData["mimeType"]?.ToString() ?? "image/jpeg"
                    });
                }
            }
        }

        await foreach (var evt in StreamInteractionAsync(input_parts, system_instruction, null, cancellation_token))
        {
            if (!string.IsNullOrEmpty(evt.Text))
            {
                yield return evt.Text;
            }
        }
    }

    /// <summary>
    /// Transcribes an audio recording using Gemini AI with high precision for programming languages and technical vocabulary.
    /// </summary>
    public async Task<string> TranscribeAudioAsync(
        string base64_audio,
        string mime_type = "audio/wav",
        string language = "en-IN",
        CancellationToken cancellation_token = default)
    {
        if (!IsApiKeyConfigured())
        {
            throw new NijexExternalServiceException("Gemini API Key is not configured.");
        }

        var config = AppSettings.values.gemini;
        string endpoint = $"{GEMINI_BASE_URL}/{config.model}:generateContent?key={config.api_key}";

        var payload = new JsonObject
        {
            ["contents"] = new JsonArray
            {
                new JsonObject
                {
                    ["parts"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["inline_data"] = new JsonObject
                            {
                                ["mime_type"] = mime_type,
                                ["data"] = base64_audio
                            }
                        },
                        new JsonObject
                        {
                            ["text"] = $"You are a professional speech-to-text transcriber for software engineering interviews (Target Language / Locale: {language}). Transcribe the spoken audio with 100% precision. Accurately preserve Indian English pronunciation, conversational fillers/affirmations like 'ok ok', 'haan', 'yeah', and all technical terms, frameworks, and programming concepts (such as React, Redux, C#, .NET, ASP.NET, Java, Python, SQL, Docker, Kubernetes, GraphQL, REST API, LeetCode, Big-O, etc.). Return ONLY the exact transcribed words. Do not add quotes, markdown formatting, explanations, or introductory text. If there is only silence, noise, or no spoken words, return an empty string."
                        }
                    }
                }
            },
            ["generationConfig"] = new JsonObject
            {
                ["temperature"] = 0.0,
                ["maxOutputTokens"] = 1024
            }
        };

        using var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        HttpResponseMessage response;
        try
        {
            response = await _http_client.PostAsync(endpoint, content, cancellation_token);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to Gemini for audio transcription");
            throw new NijexExternalServiceException("Failed to establish connection to Gemini AI service.", ex.Message);
        }

        if (!response.IsSuccessStatusCode)
        {
            string error_body = await response.Content.ReadAsStringAsync(cancellation_token);
            _logger.LogError("Gemini Transcription API returned error {StatusCode}: {ErrorBody}", response.StatusCode, error_body);
            throw new NijexExternalServiceException($"Gemini API error (HTTP {(int)response.StatusCode}): {error_body}");
        }

        string raw_json = await response.Content.ReadAsStringAsync(cancellation_token);
        string? text = _ExtractTextChunk(raw_json);
        return text?.Trim() ?? string.Empty;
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

/// <summary>
/// Event yielded during streaming from Google Gemini Interactions API.
/// </summary>
public class InteractionStreamEvent
{
    /// <summary>
    /// Text chunk from model output.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// Captured interaction ID from Google Interactions API.
    /// </summary>
    public string? InteractionId { get; set; }

    /// <summary>
    /// Whether the stream has completed.
    /// </summary>
    public bool IsComplete { get; set; }
}
