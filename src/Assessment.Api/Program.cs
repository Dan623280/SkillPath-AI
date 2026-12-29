using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Assessment.Api.Infrastructure;
using Assessment.Application;
using Assessment.Application.Common;
using Assessment.Infrastructure;
using Assessment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// ---------- Controllers / JSON (camelCase, enums como texto, fechas ISO 8601 UTC) ----------
builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// ---------- ProblemDetails (status, title, detail, traceId) ----------
builder.Services.AddProblemDetails(o =>
    o.CustomizeProblemDetails = ctx =>
    {
        var pd = ctx.ProblemDetails;
        pd.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
        pd.Detail ??= pd.Status switch
        {
            401 => "Se requiere un token JWT válido.",
            403 => "No tienes permisos para realizar esta acción.",
            404 => "El recurso solicitado no existe.",
            _ => null
        };
    });
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---------- JWT RS256 emitido por Identity (se valida localmente con la clave pública) ----------
var jwt = builder.Configuration.GetSection("Jwt");
var issuer = jwt["Issuer"] ?? "skillpath-identity";
var audience = jwt["Audience"] ?? "skillpath-api";
var publicKey = LoadPublicKey(jwt);
string[] validRoles = [Roles.Alumno, Roles.Profesor, Roles.Administrador];

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // conserva 'sub' y 'role' tal cual
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = publicKey,
            TryAllIssuerSigningKeys = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = ctx =>
            {
                var sub = ctx.Principal?.FindFirst("sub")?.Value;
                var role = ctx.Principal?.FindFirst("role")?.Value;
                if (!Guid.TryParse(sub, out _) || role is null || !validRoles.Contains(role))
                    ctx.Fail("Token sin 'sub' (UUID) o 'role' válido.");
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();

// ---------- Capas ----------
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, allowLearningMock: builder.Environment.IsDevelopment());

// ---------- Swagger con botón Bearer ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SkillPath AI - Assessment.API",
        Version = "v1",
        Description = "Evaluaciones, retos, retroalimentación y progreso."
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "JWT RS256 emitido por Identity. Pegue solo el token."
    });
    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var app = builder.Build();

if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AssessmentDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages(); // 401/403/404 sin cuerpo => ProblemDetails

if (app.Configuration.GetValue("Swagger:Enabled", app.Environment.IsDevelopment()))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "Assessment.API" })).AllowAnonymous();

app.Run();

static RsaSecurityKey LoadPublicKey(IConfigurationSection jwt)
{
    var pem = jwt["PublicKeyPem"];
    var path = jwt["PublicKeyPath"];
    if (string.IsNullOrWhiteSpace(pem) && !string.IsNullOrWhiteSpace(path) && File.Exists(path))
        pem = File.ReadAllText(path);
    if (string.IsNullOrWhiteSpace(pem))
        throw new InvalidOperationException(
            "Falta la clave pública RS256 de Identity: configure Jwt:PublicKeyPem (o Jwt:PublicKeyPath).");
    var rsa = RSA.Create();
    rsa.ImportFromPem(pem.Replace("\\n", "\n"));
    var keyId = Base64UrlEncoder.Encode(SHA256.HashData(rsa.ExportSubjectPublicKeyInfo()));
    return new RsaSecurityKey(rsa) { KeyId = keyId };
}

/// <summary>Expuesto para pruebas de integración.</summary>
public partial class Program;
