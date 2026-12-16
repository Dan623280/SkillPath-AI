using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using SkillPath.Identity.Application;
using SkillPath.Identity.Domain;

namespace SkillPath.Identity.Api;

public sealed class JwtSigningMaterial : IDisposable
{
    public const string Issuer = "skillpath-identity";
    public const string Audience = "skillpath-api";
    public const int LifetimeSeconds = 900;
    public const string AccessVersionClaim = "ver";

    private readonly RSA privateRsa;
    private readonly RSA publicRsa;
    public RsaSecurityKey SigningKey { get; }
    public RsaSecurityKey VerificationKey { get; }

    public JwtSigningMaterial(string pem)
    {
        privateRsa = RSA.Create();
        publicRsa = RSA.Create();
        try
        {
            privateRsa.ImportFromPem(pem);
            if (privateRsa.KeySize < 2048)
                throw new InvalidOperationException("La clave RSA debe tener al menos 2048 bits.");
            // Confirmar que se dispone de la parte privada sin persistirla.
            _ = privateRsa.SignData("identity-key-check"u8.ToArray(), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            publicRsa.ImportParameters(privateRsa.ExportParameters(false));
            var keyId = Base64UrlEncoder.Encode(SHA256.HashData(publicRsa.ExportSubjectPublicKeyInfo()));
            SigningKey = new RsaSecurityKey(privateRsa) { KeyId = keyId };
            VerificationKey = new RsaSecurityKey(publicRsa) { KeyId = keyId };
        }
        catch
        {
            privateRsa.Dispose();
            publicRsa.Dispose();
            throw;
        }
    }

    public TokenValidationParameters ValidationParameters() => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = VerificationKey,
        RequireSignedTokens = true,
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        RequireExpirationTime = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero,
        NameClaimType = JwtRegisteredClaimNames.Sub,
        RoleClaimType = "role"
    };

    public void Dispose()
    {
        privateRsa.Dispose();
        publicRsa.Dispose();
    }
}

public sealed class JwtTokenIssuer(JwtSigningMaterial keys, TimeProvider clock) : IAccessTokenIssuer
{
    public AccessTokenResponse Issue(User user)
    {
        var now = clock.GetUtcNow();
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim("role", user.Role.ToString()),
            new Claim(JwtSigningMaterial.AccessVersionClaim, user.AccessVersion.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };
        var jwt = new JwtSecurityToken(JwtSigningMaterial.Issuer, JwtSigningMaterial.Audience, claims,
            notBefore: now.UtcDateTime, expires: now.AddSeconds(JwtSigningMaterial.LifetimeSeconds).UtcDateTime,
            signingCredentials: new SigningCredentials(keys.SigningKey, SecurityAlgorithms.RsaSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(jwt), "Bearer", JwtSigningMaterial.LifetimeSeconds,
            user.Id, user.Role.ToString());
    }
}
