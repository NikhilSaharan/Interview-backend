using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InterviewBackend.Models;

namespace InterviewBackend.Services;

public interface IGeminiVisionService
{
    bool IsApiKeyConfigured();
    string GetCurrentModel();
    Task<string> AnalyzeProblemAsync(string targetLanguage, string imageBase64, string? additionalInstructions, CancellationToken cancellationToken = default);
    IAsyncEnumerable<string> StreamAnalyzeProblemAsync(string targetLanguage, string imageBase64, string? additionalInstructions, CancellationToken cancellationToken = default);
    IAsyncEnumerable<string> StreamChatFollowUpAsync(DsaSession session, string followUpMessage, string? targetLanguage, CancellationToken cancellationToken = default);
}
