using System;

namespace InterviewBackend.Infra.Diagnostics.Errors;

/// <summary>
/// Abstract base class for all Nijex application domain exceptions.
/// </summary>
public abstract class NijexException : Exception
{
    /// <summary>
    /// Additional structured diagnostic details.
    /// </summary>
    public object? details { get; }

    /// <summary>
    /// Initializes a new instance of the NijexException class.
    /// </summary>
    /// <param name="message">User-facing error message.</param>
    /// <param name="details">Optional internal diagnostic context.</param>
    protected NijexException(string message, object? details = null) : base(message)
    {
        this.details = details;
    }
}

/// <summary>
/// Thrown when client input fails model binding or pre-controller validation (HTTP 400).
/// </summary>
public class NijexBadRequestException(string message, object? details = null)
    : NijexException(message, details);

/// <summary>
/// Thrown when authentication credentials are missing or invalid (HTTP 401).
/// </summary>
public class NijexUnauthorizedException(string message, object? details = null)
    : NijexException(message, details);

/// <summary>
/// Thrown when access is forbidden or permissions are denied (HTTP 403).
/// </summary>
public class NijexForbiddenException(string message, object? details = null)
    : NijexException(message, details);

/// <summary>
/// Thrown when a business logic rule or state condition prevents execution (HTTP 422).
/// </summary>
public class NijexUnprocessableRequestException(string message, object? details = null)
    : NijexException(message, details);

/// <summary>
/// Thrown when an upstream third-party service fails (HTTP 502).
/// </summary>
public class NijexExternalServiceException(string message, object? details = null)
    : NijexException(message, details);

/// <summary>
/// Thrown when rate limit thresholds are exceeded (HTTP 429).
/// </summary>
public class NijexRateLimitException(string message, object? details = null)
    : NijexException(message, details);

/// <summary>
/// Thrown when an upstream call times out (HTTP 504).
/// </summary>
public class NijexTimeoutException(string message, object? details = null)
    : NijexException(message, details);
