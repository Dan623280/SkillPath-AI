using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;

namespace ComplaintsAPI.Infrastructure.LocalIdentity;

internal sealed class LocalAccessTokens(SymmetricSecurityKey signingKey)
{
    public const string Scheme = "LocalSupport";
    public const string Issuer = "skillpath-support-local";
    public const string Audience = "skillpath-support-web";

    public LocalSession Issue(LocalAccount account)
    {
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(30);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, account.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("role", account.Role),
        };
        var token = new JwtSecurityToken(
            Issuer, Audience, claims, now, expires,
            new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));

        return new LocalSession(
            new JwtSecurityTokenHandler().WriteToken(token), expires, account.Email, account.Role);
    }
}

internal sealed record LocalSession(string AccessToken, DateTime ExpiresAt, string Email, string Role);
