using InterviewBackend.Infra.Pipeline;
using InterviewBackend.Infra.Utilities;

namespace InterviewBackend.Nijex;

public partial class DocumentUploadDto : ISanitizable
{
    /// <summary>
    /// Sanitizes and normalizes input strings.
    /// </summary>
    public void Sanitize()
    {
        file_name = file_name.ExtNormalizeSpaces();

        if (!string.IsNullOrWhiteSpace(mime_type))
        {
            mime_type = mime_type.Trim().ToLowerInvariant();
        }
        else
        {
            mime_type = null;
        }

        if (!string.IsNullOrWhiteSpace(document_type))
        {
            document_type = document_type.Trim().ToLowerInvariant();
        }
        else
        {
            document_type = null;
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

        if (!string.IsNullOrWhiteSpace(message))
        {
            message = message.ExtNormalizeSpaces();
        }
        else
        {
            message = null;
        }
    }
}
