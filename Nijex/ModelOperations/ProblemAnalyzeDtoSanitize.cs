using InterviewBackend.Infra.Pipeline;
using InterviewBackend.Infra.Utilities;

namespace InterviewBackend.Nijex;

public partial class ProblemAnalyzeDto : ISanitizable
{
    /// <summary>
    /// Sanitizes and normalizes input strings.
    /// </summary>
    public void Sanitize()
    {
        if (!string.IsNullOrWhiteSpace(image_base64))
        {
            image_base64 = image_base64.Trim();
        }
        else
        {
            image_base64 = null;
        }

        if (!string.IsNullOrWhiteSpace(message))
        {
            message = message.ExtNormalizeSpaces();
        }
        else
        {
            message = null;
        }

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

        if (!string.IsNullOrWhiteSpace(additional_instructions))
        {
            additional_instructions = additional_instructions.ExtNormalizeSpaces();
        }
        else
        {
            additional_instructions = null;
        }
    }
}
