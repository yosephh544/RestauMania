using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Responses;
using AppValidationException = RestaurantManagement.Infrustructure.Common.Exceptions.ValidationException;
using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Api.Middlewares;

/// <summary>
/// Pipeline middleware that catches every unhandled exception and translates it
/// into a consistent <see cref="ApiResponse{T}"/> JSON error envelope.
/// Registered before all other middleware so it covers the entire request lifecycle.
/// </summary>
public class GlobalExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public GlobalExceptionHandlerMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionHandlerMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, response) = exception switch
        {
            AppException appEx => (
                appEx.StatusCode,
                ApiResponse<object?>.Fail(appEx.Message, appEx.ErrorCode, appEx.Errors)
            ),

            // Optimistic-concurrency loss (RowVersion mismatch or rows removed by a
            // parallel save) is a client-retryable conflict, not a server failure.
            DbUpdateConcurrencyException => (
                409,
                ApiResponse<object?>.Fail(
                    "This record changed while it was being saved. Reload the page and try again.",
                    ErrorCodes.ConcurrencyConflict)
            ),

            // Fallback: log the full details server-side, return a sanitised 500
            _ => HandleUnexpectedException(exception)
        };

        // Log server errors; app exceptions are operational and don't need error-level logging
        if (statusCode >= 500)
            _logger.LogError(exception, "Unhandled exception for {Method} {Path}",
                context.Request.Method, context.Request.Path);
        else
            _logger.LogWarning(exception, "{ErrorCode} — {Method} {Path}",
                exception switch
                {
                    AppException appEx => appEx.ErrorCode,
                    DbUpdateConcurrencyException => ErrorCodes.ConcurrencyConflict,
                    _ => ErrorCodes.UnexpectedException
                },
                context.Request.Method, context.Request.Path);

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = statusCode;

        await context.Response.WriteAsync(JsonSerializer.Serialize(response, _jsonOptions));
    }

    private static (int StatusCode, ApiResponse<object?>) HandleUnexpectedException(Exception exception)
    {
        // Never surface exception details: they can reveal schema, connection strings,
        // file paths, or other internal state. The full exception is logged above.
        return (500, ApiResponse<object?>.Fail(
            ErrorMessages.UnexpectedError,
            ErrorCodes.InternalServerError));
    }
}
