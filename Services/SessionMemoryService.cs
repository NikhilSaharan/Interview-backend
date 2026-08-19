using System.Collections.Concurrent;
using InterviewBackend.Models;

namespace InterviewBackend.Services;

public class SessionMemoryService : ISessionMemoryService
{
    private readonly ConcurrentDictionary<string, DsaSession> _sessions = new();

    public DsaSession GetOrCreateSession(string? sessionId, string defaultLanguage = "C++")
    {
        if (string.IsNullOrWhiteSpace(sessionId) || !_sessions.TryGetValue(sessionId, out var session))
        {
            var newId = string.IsNullOrWhiteSpace(sessionId) ? Guid.NewGuid().ToString() : sessionId;
            session = new DsaSession
            {
                SessionId = newId,
                TargetLanguage = defaultLanguage,
                CreatedAt = DateTime.UtcNow,
                LastUpdatedAt = DateTime.UtcNow
            };
            _sessions[newId] = session;
        }

        return session;
    }

    public DsaSession? GetSession(string sessionId)
    {
        _sessions.TryGetValue(sessionId, out var session);
        return session;
    }

    public void AddMessage(string sessionId, ChatSessionMessage message)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.Messages.Add(message);
            session.LastUpdatedAt = DateTime.UtcNow;
        }
    }

    public void UpdateLanguage(string sessionId, string language)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.TargetLanguage = language;
            session.LastUpdatedAt = DateTime.UtcNow;
        }
    }

    public IEnumerable<DsaSession> GetAllSessions()
    {
        return _sessions.Values.OrderByDescending(s => s.LastUpdatedAt);
    }

    public bool DeleteSession(string sessionId)
    {
        return _sessions.TryRemove(sessionId, out _);
    }
}
