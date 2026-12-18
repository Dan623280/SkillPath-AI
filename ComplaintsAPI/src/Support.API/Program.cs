using System.Net.Http.Headers;
using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Controllers;
using ComplaintsAPI.Infrastructure.Complaints;
using ComplaintsAPI.Infrastructure.LocalIdentity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Support");
var localSigningSecret = builder.Configuration["LocalIdentity:SigningKey"];
var useLocalAccounts = builder.Environment.IsDevelopment()
    && !string.IsNullOrWhiteSpace(connectionString)
    && !string.IsNullOrWhiteSpace(localSigningSecret);

builder.Services.AddControllers();
var authentication = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(ConfigureBearer);

if (useLocalAccounts)
{
    var signingKey = new SymmetricSecurityKey(Convert.FromBase64String(localSigningSecret!));
    authentication.AddJwtBearer(LocalAccessTokens.Scheme, options =>
    {
        ConfigureBearer(options);
        options.TokenValidationParameters.ValidIssuer = LocalAccessTokens.Issuer;
        options.TokenValidationParameters.ValidAudience = LocalAccessTokens.Audience;
        options.TokenValidationParameters.IssuerSigningKey = signingKey;
        options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.HmacSha256];
        options.TokenValidationParameters.ClockSkew = TimeSpan.Zero;
    });

    builder.Services.AddAuthorization(options => options.DefaultPolicy = new AuthorizationPolicyBuilder(
        JwtBearerDefaults.AuthenticationScheme, LocalAccessTokens.Scheme).RequireAuthenticatedUser().Build());
    builder.Services.AddSingleton(new LocalAccessTokens(signingKey));
    builder.Services.AddSingleton<IPasswordHasher<LocalAccount>, PasswordHasher<LocalAccount>>();
    builder.Services.AddScoped<LocalAccounts>();
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddFixedWindowLimiter(LocalIdentityEndpoints.RateLimitPolicy, limit =>
        {
            limit.PermitLimit = 20;
            limit.Window = TimeSpan.FromMinutes(1);
        });
    });
}
else
{
    builder.Services.AddAuthorization();
}

builder.Services.AddAuthorizationBuilder().AddPolicy(RepairProposalsController.AdministrationPolicy, policy =>
{
    policy.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme);
    if (useLocalAccounts)
    {
        policy.AddAuthenticationSchemes(LocalAccessTokens.Scheme);
    }

    policy.RequireAuthenticatedUser().RequireRole("Administrador");
});

if (string.IsNullOrWhiteSpace(connectionString))
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Configura la conexión ConnectionStrings:Support.");
    }

    builder.Services.AddSingleton<IComplaintRepository, InMemoryComplaintStore>();
}
else
{
    builder.Services.AddDbContext<ComplaintsDbContext>(options =>
        options.UseNpgsql(connectionString, postgres =>
            postgres.MigrationsHistoryTable("__EFMigrationsHistory", ComplaintsDbContext.Schema)));
    builder.Services.AddScoped<IComplaintRepository, PostgresComplaintRepository>();
}
var groqApiKey = builder.Configuration["Groq:ApiKey"];
if (!string.IsNullOrWhiteSpace(groqApiKey))
{
    builder.Services.AddHttpClient<IComplaintClassifier, GroqComplaintClassifier>(ConfigureGroq);
    builder.Services.AddHttpClient<IRepairProposer, GroqRepairProposer>(ConfigureGroq);

    void ConfigureGroq(HttpClient client)
    {
        client.BaseAddress = new Uri("https://api.groq.com/openai/v1/");
        client.Timeout = TimeSpan.FromSeconds(10);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", groqApiKey);
    }
}

builder.Services.AddScoped<RegisterComplaint>();
builder.Services.AddScoped<ListComplaints>();
builder.Services.AddScoped<ClassifyComplaint>();
builder.Services.AddScoped<ReadComplaintHistory>();
builder.Services.AddScoped<ChangeComplaintStatus>();
builder.Services.AddScoped<GenerateRepairProposal>();
builder.Services.AddScoped<ReviewRepairProposals>();
builder.Services.AddScoped<ExecuteRepair>();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
        };
        return Task.CompletedTask;
    });
    options.AddOperationTransformer((operation, context, _) =>
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = [],
            });
        }
        return Task.CompletedTask;
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "ComplaintsAPI v1"));
}

if (useLocalAccounts && app.Configuration.GetValue<bool>("LocalIdentity:ProvisionAdmin"))
{
    var email = app.Configuration["LocalIdentity:AdminEmail"]
        ?? throw new InvalidOperationException("Falta el correo del administrador local.");
    var password = app.Configuration["LocalIdentity:AdminPassword"]
        ?? throw new InvalidOperationException("Falta la contraseña del administrador local.");
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<LocalAccounts>()
        .ProvisionAdministratorAsync(email, password, CancellationToken.None);
    return;
}

app.UseHttpsRedirection();
app.UseAuthentication();

if (useLocalAccounts)
{
    app.UseRateLimiter();
    app.MapLocalIdentity();
}

app.UseAuthorization();
app.MapControllers();
app.Run();

static void ConfigureBearer(JwtBearerOptions options)
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters.RoleClaimType = "role";
    options.TokenValidationParameters.ValidateIssuer = true;
    options.TokenValidationParameters.ValidateAudience = true;
    options.TokenValidationParameters.ValidateIssuerSigningKey = true;
    options.TokenValidationParameters.ValidateLifetime = true;
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = context =>
        {
            var subjects = context.Principal?.FindAll("sub").ToArray() ?? [];
            if (subjects.Length != 1 || !Guid.TryParse(subjects[0].Value, out var userId) || userId == Guid.Empty)
            {
                context.Fail("El token debe identificar un usuario con un UUID.");
            }

            return Task.CompletedTask;
        }
    };
}
