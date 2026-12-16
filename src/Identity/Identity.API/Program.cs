using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using SkillPath.Identity.Api;
using SkillPath.Identity.Application;
using SkillPath.Identity.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var connection = builder.Configuration.GetConnectionString("Identity")
    ?? throw new InvalidOperationException("Configura ConnectionStrings:Identity.");
var privateKeyPath = builder.Configuration["Jwt:PrivateKeyPath"];
var privatePem = builder.Configuration["Jwt:PrivateKeyPem"];
if (string.IsNullOrWhiteSpace(privatePem) && !string.IsNullOrWhiteSpace(privateKeyPath))
    privatePem = File.ReadAllText(privateKeyPath);
if (string.IsNullOrWhiteSpace(privatePem))
    throw new InvalidOperationException("Configura una clave RSA privada en Jwt:PrivateKeyPath o Jwt:PrivateKeyPem.");
var keys = new JwtSigningMaterial(privatePem);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(keys);
builder.Services.AddSingleton<IAccessTokenIssuer, JwtTokenIssuer>();
builder.Services.AddSingleton<IPasswordService, IdentityPasswordService>();
builder.Services.AddDbContext<IdentityDbContext>(options => IdentityDbContext.UseIdentityPostgres(options, connection));
builder.Services.AddScoped<IUserStore, PostgresUserStore>();
builder.Services.AddScoped<IdentityService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = keys.ValidationParameters();
    options.IncludeErrorDetails = false;
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var principal = context.Principal;
            if (!Guid.TryParse(principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId) ||
                !Guid.TryParse(principal?.FindFirst(JwtSigningMaterial.AccessVersionClaim)?.Value, out var version))
            {
                context.Fail("Identidad inválida.");
                return;
            }
            var service = context.HttpContext.RequestServices.GetRequiredService<IdentityService>();
            if (!await service.ValidateSessionAsync(userId, principal?.FindFirst("role")?.Value,
                    version, context.HttpContext.RequestAborted))
                context.Fail("Cuenta o sesión no disponible.");
        }
    };
});
builder.Services.AddAuthorization();

builder.Services.AddControllers();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
});
builder.Services.AddExceptionHandler<IdentityExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "SkillPath AI - Identity API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        Description = "Introduce el accessToken obtenido con POST /api/auth/login."
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});
var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (builder.Environment.IsDevelopment() && origins.Length == 0)
    origins = ["http://localhost:4200"];
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRouting();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "healthy" })).AllowAnonymous();
app.MapGet("/health/ready", async (IdentityDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ready" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable)).AllowAnonymous();

if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup") ||
    builder.Configuration.GetValue<bool>("BootstrapAdmin:Enabled"))
{
    await using var scope = app.Services.CreateAsyncScope();
    if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
        await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
    if (builder.Configuration.GetValue<bool>("BootstrapAdmin:Enabled"))
        await scope.ServiceProvider.GetRequiredService<IdentityService>().BootstrapAdminAsync(
            builder.Configuration["BootstrapAdmin:Email"], builder.Configuration["BootstrapAdmin:Password"],
            CancellationToken.None);
}

app.Lifetime.ApplicationStopped.Register(keys.Dispose);
app.Run();

public partial class Program { }
