using InterviewBackend.Infra.Pipeline;
using InterviewBackend.Infra.Utilities;

namespace InterviewBackend.Nijex;

public partial class ChatFollowUpDto : ISanitizable
{
    /// <summary>
    /// Sanitizes and normalizes input strings.
    /// </summary>
    public void Sanitize()
    {
        message = message.ExtNormalizeSpaces();

        if (!string.IsNullOrWhiteSpace(session_id))
        {
            session_id = session_id.Trim();
        }
        else
        {
            session_id = null;
        }

        if (!string.IsNullOrWhiteSpace(target_language))
        {
            target_language = target_language.ExtNormalizeSpaces();
        }
        else
        {
            target_language = null;
        }
    }
}
