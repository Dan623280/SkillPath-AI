using System.Security.Cryptography;
using Billing.API.Middleware;
using Billing.Application;
using Billing.Infrastructure;
using Billing.Infrastructure.Persistence.Seed;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Registrar las capas de la aplicación.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Obtener la configuración JWT.
var jwtSettings = builder.Configuration.GetSection("Jwt");

var issuer = jwtSettings["Issuer"]
    ?? throw new InvalidOperationException("No se configuró Jwt:Issuer.");

var audience = jwtSettings["Audience"]
    ?? throw new InvalidOperationException("No se configuró Jwt:Audience.");

var publicKeyPath = jwtSettings["PublicKeyPath"]
    ?? throw new InvalidOperationException("No se configuró Jwt:PublicKeyPath.");

// Construir la ruta completa del archivo PEM.
var fullPublicKeyPath = Path.Combine(
    builder.Environment.ContentRootPath,
    publicKeyPath);

// Comprobar que existe el archivo de clave pública.
if (!File.Exists(fullPublicKeyPath))
{
    throw new FileNotFoundException(
        "No se encontró el archivo de clave pública de Identity.",
        fullPublicKeyPath);
}

// Leer e importar la clave pública RSA.
var rsa = RSA.Create();
rsa.ImportFromPem(File.ReadAllText(fullPublicKeyPath));

// Registrar RSA para utilizarlo durante la validación de tokens.
builder.Services.AddSingleton(rsa);

var signingKey = new RsaSecurityKey(rsa);

// Configurar autenticación JWT.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Mantener los nombres originales de los claims de Identity.
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,

            ValidateAudience = true,
            ValidAudience = audience,

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,

            RequireSignedTokens = true,
            ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },

            // Identificar al usuario mediante el claim "sub".
            NameClaimType = "sub",

            // Identificar sus permisos mediante el claim "role".
            RoleClaimType = "role"
        };
    });

// Registrar autorización.
builder.Services.AddAuthorization();

// Registrar servicios de OpenAPI y Swagger.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Registrar controladores.
builder.Services.AddControllers();

var app = builder.Build();

// Inicializar los planes predeterminados.
using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider
        .GetRequiredService<BillingDataSeeder>();

    await seeder.SeedAsync();
}

// Registrar el middleware global de excepciones.
app.UseMiddleware<GlobalExceptionMiddleware>();

// Configurar Swagger para el entorno de desarrollo.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Formato ProblemDetails para respuestas HTTP 401 y 403.
app.UseStatusCodePages(async statusCodeContext =>
{
    var context = statusCodeContext.HttpContext;
    var statusCode = context.Response.StatusCode;

    if (statusCode is not (401 or 403))
        return;

    var problemDetails = new ProblemDetails
    {
        Status = statusCode,
        Title = statusCode == 401
            ? "No autenticado"
            : "Acceso denegado",
        Detail = statusCode == 401
            ? "Se requiere un token válido para acceder a este recurso."
            : "No tienes permisos para acceder a este recurso.",
        Instance = context.Request.Path
    };

    context.Response.ContentType = "application/problem+json";

    await context.Response.WriteAsJsonAsync(
        problemDetails,
        options: null,
        contentType: "application/problem+json");
});

// Primero se identifica al usuario.
app.UseAuthentication();

// Después se comprueban sus permisos.
app.UseAuthorization();

// Mapear los controladores.
app.MapControllers();

app.Run();