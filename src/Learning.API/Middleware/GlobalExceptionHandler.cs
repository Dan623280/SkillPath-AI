using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Learning.Application.Exceptions;
using Learning.Domain.Exceptions;

namespace Learning.API.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, errorCode, errors) = MapException(exception);

        if (statusCode == HttpStatusCode.InternalServerError)
        {
            _logger.LogError(
                exception,
                "Unhandled server exception on {Method} {Path} (TraceId: {TraceId})",
                httpContext.Request.Method,
                httpContext.Request.Path,
                httpContext.TraceIdentifier);
        }
        else
        {
            _logger.LogWarning(
                "Handled exception ({StatusCode} {ErrorCode}) on {Method} {Path}: {Message}",
                (int)statusCode,
                errorCode,
                httpContext.Request.Method,
                httpContext.Request.Path,
                exception.Message);
        }

        var safeDetail = statusCode == HttpStatusCode.InternalServerError
            ? "An unexpected internal server error occurred. Please try again later."
            : exception.Message;

        httpContext.Response.StatusCode = (int)statusCode;
        httpContext.Response.ContentType = "application/problem+json; charset=utf-8";

        var payload = new
        {
            type = $"https://httpstatuses.com/{(int)statusCode}",
            title,
            status = (int)statusCode,
            code = errorCode,
            detail = safeDetail,
            instance = httpContext.Request.Path.Value,
            traceId = httpContext.TraceIdentifier,
            errors,
            timestamp = DateTime.UtcNow
        };

        await httpContext.Response.WriteAsync(
            JsonSerializer.Serialize(payload, JsonOptions),
            cancellationToken);

        return true;
    }

    private static (HttpStatusCode StatusCode, string Title, string ErrorCode, object? Errors) MapException(Exception exception) =>
        exception switch
        {
            ValidationException valEx => (
                HttpStatusCode.BadRequest,
                "Validation Error",
                "Validation.Failed",
                valEx.Errors),

            InvalidDomainValueException domValEx => (
                HttpStatusCode.BadRequest,
                "Invalid Domain Value",
                domValEx.ErrorCode,
                new Dictionary<string, string[]> { [domValEx.PropertyName] = [domValEx.Message] }),

            UnauthorizedException unauthEx => (
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                unauthEx.ErrorCode,
                null),

            ForbiddenAccessException forbEx => (
                HttpStatusCode.Forbidden,
                "Forbidden",
                forbEx.ErrorCode,
                null),

            CourseOwnershipException ownEx => (
                HttpStatusCode.Forbidden,
                "Forbidden Course Ownership",
                ownEx.ErrorCode,
                new { courseId = ownEx.CourseId }),

            NotFoundException notFoundEx => (
                HttpStatusCode.NotFound,
                "Resource Not Found",
                notFoundEx.ErrorCode,
                null),

            DuplicateEnrollmentException dupEnrollEx => (
                HttpStatusCode.Conflict,
                "Duplicate Enrollment",
                dupEnrollEx.ErrorCode,
                new { userId = dupEnrollEx.UserId, courseId = dupEnrollEx.CourseId }),

            DuplicateOrderException dupOrderEx => (
                HttpStatusCode.Conflict,
                "Duplicate Order Index",
                dupOrderEx.ErrorCode,
                new { entity = dupOrderEx.EntityName, orderIndex = dupOrderEx.OrderIndex }),

            IncompleteCourseForPublicationException pubEx => (
                HttpStatusCode.Conflict,
                "Course Not Ready For Publication",
                pubEx.ErrorCode,
                new { reasons = pubEx.Reasons }),

            ConflictException confEx => (
                HttpStatusCode.Conflict,
                "Resource Conflict",
                confEx.ErrorCode,
                null),

            BusinessRuleException ruleEx => (
                HttpStatusCode.Conflict,
                "Business Rule Violation",
                ruleEx.ErrorCode,
                null),

            ExternalServiceUnavailableException depEx => (
                HttpStatusCode.ServiceUnavailable,
                "External Dependency Unavailable",
                depEx.ErrorCode,
                new { service = depEx.ServiceName }),

            DomainException domEx => (
                HttpStatusCode.BadRequest,
                "Domain Error",
                domEx.ErrorCode,
                null),

            _ => (
                HttpStatusCode.InternalServerError,
                "Internal Server Error",
                "Server.UnexpectedError",
                null)
        };
}
