using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Learning.Application.Exceptions;
using Learning.Domain.Enums;
using Learning.Infrastructure.Configuration;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Learning.API.Security;

internal static class InternalServiceKeyVerifier
{
    public const string HeaderName = "X-Internal-Service-Key";

    public static bool HasHeader(HttpRequest request, out string providedKey)
    {
        if (request.Headers.TryGetValue(HeaderName, out var values))
        {
            providedKey = values.FirstOrDefault() ?? string.Empty;
            return true;
        }

        providedKey = string.Empty;
        return false;
    }

    public static bool IsValidKey(string expectedKey, string providedKey)
    {
        if (string.IsNullOrWhiteSpace(expectedKey) || string.IsNullOrWhiteSpace(providedKey))
            return false;

        var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
        var providedBytes = Encoding.UTF8.GetBytes(providedKey);

        return expectedBytes.Length == providedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }
}

/// <summary>
/// Protects internal Support repair endpoints (RB-07): requires either a valid
/// Support-scoped X-Internal-Service-Key header (constant-time comparison) or an authenticated Administrador JWT.
/// Never accepts credentials belonging to other services (least privilege — RNF-09).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InternalSupportAuthorizeAttribute : Attribute, IAsyncAuthorizationFilter
{
    public const string HeaderName = InternalServiceKeyVerifier.HeaderName;
    public const string InternalSupportItemKey = "Learning.IsInternalSupportService";

    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var httpContext = context.HttpContext;
        var settings = httpContext.RequestServices.GetRequiredService<IOptions<ExternalServicesSettings>>().Value;

        if (InternalServiceKeyVerifier.HasHeader(httpContext.Request, out var providedKey))
        {
            if (InternalServiceKeyVerifier.IsValidKey(settings.InternalSupportApiKey, providedKey))
            {
                httpContext.Items[InternalSupportItemKey] = true;
                return Task.CompletedTask;
            }

            throw new UnauthorizedException(
                $"The provided '{HeaderName}' credential is invalid for Support catalog repair.",
                "Support.InvalidCredential");
        }

        if (httpContext.User?.Identity?.IsAuthenticated == true)
        {
            var role = httpContext.User.FindFirstValue("role") ?? httpContext.User.FindFirstValue(ClaimTypes.Role);
            if (string.Equals(role, RoleNames.Admin, StringComparison.Ordinal))
            {
                httpContext.Items[InternalSupportItemKey] = false;
                return Task.CompletedTask;
            }

            throw new ForbiddenAccessException(
                "Only Support internal credentials or an Administrator can execute authorized catalog repairs (RB-07).",
                "Support.RepairForbidden");
        }

        throw new UnauthorizedException(
            $"A valid '{HeaderName}' credential or Administrator Bearer JWT is required.",
            "Support.CredentialRequired");
    }
}

/// <summary>
/// Protects the Tutors.API published content contract (GET /api/courses/{id}/tutor-context):
/// accepts either a valid Tutors-scoped X-Internal-Service-Key (least privilege — never accepts Support's key)
/// or an authenticated user JWT (subsequently verified for active account, enrollment, and Premium tier).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class TutorsContractAuthorizeAttribute : Attribute, IAsyncAuthorizationFilter
{
    public const string HeaderName = InternalServiceKeyVerifier.HeaderName;
    public const string InternalTutorsItemKey = "Learning.IsInternalTutorsService";

    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var httpContext = context.HttpContext;
        var settings = httpContext.RequestServices.GetRequiredService<IOptions<ExternalServicesSettings>>().Value;

        if (InternalServiceKeyVerifier.HasHeader(httpContext.Request, out var providedKey))
        {
            if (InternalServiceKeyVerifier.IsValidKey(settings.InternalTutorsApiKey, providedKey))
            {
                httpContext.Items[InternalTutorsItemKey] = true;
                return Task.CompletedTask;
            }

            throw new UnauthorizedException(
                $"The provided '{HeaderName}' credential is invalid for the Tutors published content contract.",
                "Tutors.InvalidCredential");
        }

        if (httpContext.User?.Identity?.IsAuthenticated == true)
        {
            httpContext.Items[InternalTutorsItemKey] = false;
            return Task.CompletedTask;
        }

        throw new UnauthorizedException(
            $"A valid Tutors '{HeaderName}' credential or authenticated Bearer JWT is required.",
            "Tutors.CredentialRequired");
    }
}
