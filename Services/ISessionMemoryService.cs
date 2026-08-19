using InterviewBackend.Models;

namespace InterviewBackend.Services;

public interface ISessionMemoryService
{
    DsaSession GetOrCreateSession(string? sessionId, string defaultLanguage = "C++");
    DsaSession? GetSession(string sessionId);
    void AddMessage(string sessionId, ChatSessionMessage message);
    void UpdateLanguage(string sessionId, string language);
    IEnumerable<DsaSession> GetAllSessions();
    bool DeleteSession(string sessionId);
}
