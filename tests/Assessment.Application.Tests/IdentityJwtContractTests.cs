using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Assessment.Application.Common;
using Microsoft.IdentityModel.Tokens;

namespace Assessment.Application.Tests;

/// <summary>
/// Verifica compatibilidad 1:1 con los tokens RS256 emitidos por Identity.API
/// (iss=skillpath-identity, aud=skillpath-api, sub=UUID, role, ver, jti, iat, exp, kid=SHA256-SPKI).
/// </summary>
public class IdentityJwtContractTests
{
    private static (RSA PrivateRsa, string PublicPem, string KeyId) CreateIdentityKeyPair()
    {
        var rsa = RSA.Create(2048);
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        var keyId = Base64UrlEncoder.Encode(SHA256.HashData(rsa.ExportSubjectPublicKeyInfo()));
        return (rsa, publicPem, keyId);
    }

    private static string IssueIdentityToken(
        RSA privateRsa,
        string keyId,
        Guid userId,
        string role,
        string issuer = "skillpath-identity",
        string audience = "skillpath-api",
        TimeSpan? lifetime = null)
    {
        var now = DateTimeOffset.UtcNow;
        var exp = now.Add(lifetime ?? TimeSpan.FromMinutes(15));
        var nbf = exp < now ? exp.AddMinutes(-15) : now.AddSeconds(-5);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim("role", role),
            new Claim("ver", Guid.NewGuid().ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(JwtRegisteredClaimNames.Iat, nbf.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };
        var signingKey = new RsaSecurityKey(privateRsa) { KeyId = keyId };
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: nbf.UtcDateTime,
            expires: exp.UtcDateTime,
            signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static TokenValidationParameters BuildAssessmentValidationParameters(string publicPem)
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(publicPem);
        var keyId = Base64UrlEncoder.Encode(SHA256.HashData(rsa.ExportSubjectPublicKeyInfo()));
        var key = new RsaSecurityKey(rsa) { KeyId = keyId };

        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "skillpath-identity",
            ValidateAudience = true,
            ValidAudience = "skillpath-api",
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            TryAllIssuerSigningKeys = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    }

    [Theory]
    [InlineData(Roles.Alumno)]
    [InlineData(Roles.Profesor)]
    [InlineData(Roles.Administrador)]
    public void IdentityIssuedToken_ValidatesSuccessfully_WithSubAndRolePreserved(string role)
    {
        var (privateRsa, publicPem, keyId) = CreateIdentityKeyPair();
        using var disposable = privateRsa;
        var userId = Guid.NewGuid();
        var jwt = IssueIdentityToken(privateRsa, keyId, userId, role);

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(jwt, BuildAssessmentValidationParameters(publicPem), out var validated);

        Assert.NotNull(validated);
        Assert.Equal(userId.ToString(), principal.FindFirst("sub")?.Value);
        Assert.Equal(role, principal.FindFirst("role")?.Value);
        Assert.True(principal.IsInRole(role));
    }

    [Fact]
    public void TokenSignedWithDifferentKey_IsRejected()
    {
        var (attackerRsa, _, attackerKeyId) = CreateIdentityKeyPair();
        var (identityRsa, identityPublicPem, _) = CreateIdentityKeyPair();
        using var d1 = attackerRsa;
        using var d2 = identityRsa;

        var forgedJwt = IssueIdentityToken(attackerRsa, attackerKeyId, Guid.NewGuid(), Roles.Administrador);
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };

        Assert.ThrowsAny<SecurityTokenValidationException>(() =>
            handler.ValidateToken(forgedJwt, BuildAssessmentValidationParameters(identityPublicPem), out _));
    }

    [Fact]
    public void ExpiredToken_IsRejected()
    {
        var (privateRsa, publicPem, keyId) = CreateIdentityKeyPair();
        using var disposable = privateRsa;
        var expiredJwt = IssueIdentityToken(privateRsa, keyId, Guid.NewGuid(), Roles.Alumno, lifetime: TimeSpan.FromMinutes(-5));

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };

        Assert.Throws<SecurityTokenExpiredException>(() =>
            handler.ValidateToken(expiredJwt, BuildAssessmentValidationParameters(publicPem), out _));
    }

    [Fact]
    public void TokenWithWrongIssuerOrAudience_IsRejected()
    {
        var (privateRsa, publicPem, keyId) = CreateIdentityKeyPair();
        using var disposable = privateRsa;
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var parameters = BuildAssessmentValidationParameters(publicPem);

        var badIssuer = IssueIdentityToken(privateRsa, keyId, Guid.NewGuid(), Roles.Alumno, issuer: "other-issuer");
        var badAudience = IssueIdentityToken(privateRsa, keyId, Guid.NewGuid(), Roles.Alumno, audience: "other-api");

        Assert.Throws<SecurityTokenInvalidIssuerException>(() => handler.ValidateToken(badIssuer, parameters, out _));
        Assert.Throws<SecurityTokenInvalidAudienceException>(() => handler.ValidateToken(badAudience, parameters, out _));
    }
}
