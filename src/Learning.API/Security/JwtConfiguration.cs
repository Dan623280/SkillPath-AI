using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Learning.API.Security;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "skillpath-identity";
    public string Audience { get; set; } = "skillpath-api";
    public string? PublicKeyPem { get; set; }
    public string? PublicKeyPath { get; set; }
    public string? SymmetricKey { get; set; }
    public int ClockSkewSeconds { get; set; } = 30;
}

public static class JwtConfiguration
{
    public static IServiceCollection AddSkillPathJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var section = configuration.GetSection(JwtSettings.SectionName);
        services.Configure<JwtSettings>(section);
        var settings = section.Get<JwtSettings>() ?? new JwtSettings();

        var signingKeys = BuildValidationKeys(settings);
        if (signingKeys.Count == 0)
        {
            throw new InvalidOperationException(
                "At least one JWT validation key ('Jwt:PublicKeyPem', 'Jwt:PublicKeyPath', or 'Jwt:SymmetricKey') must be configured.");
        }

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.RequireHttpsMetadata = !environment.IsDevelopment();
                options.SaveToken = false;
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    IssuerSigningKeys = signingKeys,
                    NameClaimType = "sub",
                    RoleClaimType = "role",
                    ClockSkew = TimeSpan.FromSeconds(Math.Clamp(settings.ClockSkewSeconds, 0, 120))
                };

                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        context.Response.ContentType = "application/problem+json; charset=utf-8";

                        var payload = JsonSerializer.Serialize(new
                        {
                            type = "https://httpstatuses.com/401",
                            title = "Unauthorized",
                            status = 401,
                            code = "Auth.TokenRequired",
                            detail = "A valid JWT Bearer token issued by Identity is required to access this endpoint.",
                            instance = context.Request.Path.Value,
                            traceId = context.HttpContext.TraceIdentifier,
                            timestamp = DateTime.UtcNow
                        });

                        await context.Response.WriteAsync(payload);
                    },
                    OnForbidden = async context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        context.Response.ContentType = "application/problem+json; charset=utf-8";

                        var payload = JsonSerializer.Serialize(new
                        {
                            type = "https://httpstatuses.com/403",
                            title = "Forbidden",
                            status = 403,
                            code = "Auth.InsufficientRole",
                            detail = "You do not have the required role or permission to perform this operation.",
                            instance = context.Request.Path.Value,
                            traceId = context.HttpContext.TraceIdentifier,
                            timestamp = DateTime.UtcNow
                        });

                        await context.Response.WriteAsync(payload);
                    }
                };
            });

        services.AddAuthorization();
        return services;
    }

    private static List<SecurityKey> BuildValidationKeys(JwtSettings settings)
    {
        var keys = new List<SecurityKey>();

        var pem = settings.PublicKeyPem;
        if (string.IsNullOrWhiteSpace(pem) && !string.IsNullOrWhiteSpace(settings.PublicKeyPath) && File.Exists(settings.PublicKeyPath))
        {
            pem = File.ReadAllText(settings.PublicKeyPath);
        }

        if (!string.IsNullOrWhiteSpace(pem))
        {
            // Intentionally not disposed: RsaSecurityKey retains this RSA instance for application lifetime signature verification.
            var rsa = RSA.Create();
            rsa.ImportFromPem(pem.Replace("\\n", "\n", StringComparison.Ordinal));
            keys.Add(new RsaSecurityKey(rsa));
        }

        if (!string.IsNullOrWhiteSpace(settings.SymmetricKey))
        {
            var keyBytes = Encoding.UTF8.GetBytes(settings.SymmetricKey);
            if (keyBytes.Length < 32)
            {
                throw new InvalidOperationException("Configured 'Jwt:SymmetricKey' must be at least 32 bytes long for HS256.");
            }

            keys.Add(new SymmetricSecurityKey(keyBytes));
        }

        return keys;
    }
}
