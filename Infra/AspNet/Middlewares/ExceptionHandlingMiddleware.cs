using System;
using System.Text.Json;
using System.Threading.Tasks;
using InterviewBackend.Infra.Diagnostics.Errors;
using Microsoft.AspNetCore.Http;
using Serilog;

namespace InterviewBackend.Infra.AspNet.Middlewares;

/// <summary>
/// Global middleware that intercepts unhandled exceptions and writes structured ErrorModel responses.
/// </summary>
public class ExceptionHandlingMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;

    /// <summary>
    /// Executes the middleware pipeline with global try-catch wrapping.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException)
        {
            // Client aborted or closed SSE streaming connection - clean termination
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted)
            {
                return;
            }
            await _HandleExceptionAsync(context, ex);
        }
    }

    private static async Task _HandleExceptionAsync(HttpContext context, Exception exception)
    {
        int status_code = StatusCodes.Status500InternalServerError;
        string error_code = "Internal Server Error";
        string? message = "An unexpected error occurred while processing your request.";
        object? details = null;

        if (exception is NijexException nijex_ex)
        {
            details = nijex_ex.details;
            message = nijex_ex.Message;

            switch (nijex_ex)
            {
                case NijexBadRequestException:
                    status_code = StatusCodes.Status400BadRequest;
                    error_code = "Bad Request";
                    break;

                case NijexUnauthorizedException:
                    status_code = StatusCodes.Status401Unauthorized;
                    error_code = "Unauthenticated";
                    break;

                case NijexForbiddenException:
                    status_code = StatusCodes.Status403Forbidden;
                    error_code = "Unauthorized";
                    break;

                case NijexUnprocessableRequestException:
                    status_code = StatusCodes.Status422UnprocessableEntity;
                    error_code = "Unprocessable Request";
                    break;

                case NijexExternalServiceException:
                    status_code = StatusCodes.Status502BadGateway;
                    error_code = "External Service Error";
                    break;

                case NijexRateLimitException:
                    status_code = StatusCodes.Status429TooManyRequests;
                    error_code = "Too Many Requests";
                    break;

                case NijexTimeoutException:
                    status_code = StatusCodes.Status504GatewayTimeout;
                    error_code = "Gateway Timeout";
                    break;
            }

            Log.Warning(exception, "Handled application exception: {ErrorCode} - {Message}", error_code, message);
        }
        else
        {
            Log.Error(exception, "Unhandled server error: {Message}", exception.Message);
        }

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = status_code;

        ErrorModel response_model = new()
        {
            error = error_code,
            message = message,
            details = details
        };

        string json = JsonSerializer.Serialize(response_model, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        });

        await context.Response.WriteAsync(json);
    }
}
