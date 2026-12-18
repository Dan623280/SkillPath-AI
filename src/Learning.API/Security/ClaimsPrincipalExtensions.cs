using System.Security.Claims;
using Learning.Application.DTOs;
using Learning.Application.Exceptions;
using Learning.Domain.Enums;

namespace Learning.API.Security;

public static class ClaimsPrincipalExtensions
{
    public static CurrentUserActor GetRequiredActor(this HttpContext httpContext)
    {
        var actor = httpContext.GetOptionalActor();
        return actor ?? throw new UnauthorizedException("A valid authenticated user context with UUID 'sub' and valid 'role' claim is required.");
    }

    public static CurrentUserActor? GetOptionalActor(this HttpContext httpContext)
    {
        var user = httpContext.User;
        if (user?.Identity?.IsAuthenticated != true)
            return null;

        var subClaim = user.FindFirstValue("sub")
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(subClaim, out var userId) || userId == Guid.Empty)
            throw new UnauthorizedException("JWT 'sub' claim must contain a valid UUID.", "Auth.InvalidSubjectClaim");

        var role = user.FindFirstValue("role")
            ?? user.FindFirstValue(ClaimTypes.Role);

        if (!RoleNames.IsValid(role))
            throw new ForbiddenAccessException("JWT 'role' claim is missing or not recognized.", "Auth.InvalidRoleClaim");

        var bearerToken = ExtractBearerToken(httpContext.Request);
        return new CurrentUserActor(userId, role!, bearerToken);
    }

    private static string? ExtractBearerToken(HttpRequest request)
    {
        if (!request.Headers.TryGetValue("Authorization", out var headerValues))
            return null;

        var header = headerValues.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(header) || !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return null;

        return header["Bearer ".Length..].Trim();
    }
}
