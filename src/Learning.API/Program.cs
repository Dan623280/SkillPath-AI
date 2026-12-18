using System.Text.Json;
using System.Text.Json.Serialization;
using Learning.API.Middleware;
using Learning.API.OpenApi;
using Learning.API.Security;
using Learning.Application;
using Learning.Infrastructure;
using Learning.Infrastructure.Persistence.Seeders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Clean Architecture Dependency Injection
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration, builder.Environment.IsDevelopment());

// 2. Centralized RFC 7807 ProblemDetails Exception Handling
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 3. REST Controllers with camelCase JSON & Unified 400 Validation Responses
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(
                    entry => string.IsNullOrWhiteSpace(entry.Key) ? "request" : entry.Key,
                    entry => entry.Value!.Errors
                        .Select(err => string.IsNullOrWhiteSpace(err.ErrorMessage)
                            ? "The provided value is invalid."
                            : err.ErrorMessage)
                        .ToArray());

            var payload = new
            {
                type = "https://httpstatuses.com/400",
                title = "Validation Error",
                status = StatusCodes.Status400BadRequest,
                code = "Validation.Failed",
                detail = "One or more request parameters or JSON fields are invalid.",
                instance = context.HttpContext.Request.Path.Value,
                traceId = context.HttpContext.TraceIdentifier,
                errors,
                timestamp = DateTime.UtcNow
            };

            return new BadRequestObjectResult(payload)
            {
                ContentTypes = { "application/problem+json" }
            };
        };
    });

// 4. Explicit CORS Whitelist for Shared Angular Frontend
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:4200", "http://127.0.0.1:4200"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials();
    });
});

// 5. Shared JWT Authentication (Identity.API) & Role-Based Authorization
builder.Services.AddSkillPathJwtAuthentication(builder.Configuration, builder.Environment);

// 6. OpenAPI / Swagger UI & Scalar API Reference
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SkillPath AI — Learning.API",
        Version = "v1",
        Description = "Clean Architecture REST API for SkillPath AI Learning module (Port 5003 · PostgreSQL schema `learning`): course catalog with requirements, categories, modules with reusable methodology template, lessons, resources, enrollments, Premium access verification, Tutors published content contract, and Support catalog repair."
    });

    options.OrderActionsBy(apiDesc =>
        apiDesc.ActionDescriptor.AttributeRouteInfo?.Name ?? apiDesc.RelativePath ?? string.Empty);
    options.DocumentFilter<OpenApiDocumentOrderFilter>();
    options.SchemaFilter<OpenApiRequestExamplesFilter>();

    var xmlFilename = $"{typeof(Program).Assembly.GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFilename);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT issued by Identity.API (POST /api/auth/login)."
    });

    options.AddSecurityDefinition("InternalServiceKey", new OpenApiSecurityScheme
    {
        Name = InternalSupportAuthorizeAttribute.HeaderName,
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "Scoped internal service credential: Support key for RB-07 catalog repair OR Tutors key for GET /api/courses/{id}/tutor-context (least privilege)."
    });

    options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer", doc),
            new List<string>()
        }
    });
});

var app = builder.Build();

// 7. Automatic Schema Creation, EF Core Migration & Idempotent Demo Seeding
if (builder.Configuration.GetValue("AutoMigrateAndSeed", true))
{
    using var scope = app.Services.CreateScope();
    var seeder = scope.ServiceProvider.GetRequiredService<IDbSeeder>();
    await seeder.SeedAsync();
}

// 8. HTTP Pipeline
app.UseExceptionHandler();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Learning.API v1");
    c.RoutePrefix = "swagger";
    c.EnablePersistAuthorization();
    c.InjectJavascript("/swagger/swagger-order.js");
});

app.MapGet("/swagger/swagger-order.js", () => Results.Content(
    """
    (function () {
      var originalOnLoad = window.onload;
      window.onload = function () {
        var originalBundle = window.SwaggerUIBundle;
        if (originalBundle) {
          var wrappedBundle = function (cfg) {
            cfg.operationsSorter = function (a, b) {
              var idA = (a.get("operation") && a.get("operation").get("operationId")) || "";
              var idB = (b.get("operation") && b.get("operation").get("operationId")) || "";
              return idA.localeCompare(idB);
            };
            return originalBundle(cfg);
          };
          Object.assign(wrappedBundle, originalBundle);
          window.SwaggerUIBundle = wrappedBundle;
        }
        if (originalOnLoad) {
          originalOnLoad();
        }
      };
    })();
    """,
    "application/javascript; charset=utf-8"))
    .AllowAnonymous()
    .ExcludeFromDescription();

app.MapScalarApiReference(options =>
{
    options.WithOpenApiRoutePattern("/swagger/v1/swagger.json");
    options.WithTitle("Learning.API - Scalar");
    options.WithTheme(ScalarTheme.Moon);
});

if (!app.Environment.IsDevelopment() && builder.Configuration.GetValue("EnableHttpsRedirection", false))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors("FrontendPolicy");

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => Results.Ok(new
{
    service = "Learning.API",
    product = "SkillPath AI",
    module = "learning",
    schema = "learning",
    port = 5003,
    version = "v1",
    status = "Online",
    architecture = "Clean Architecture (.NET 10 / PostgreSQL)",
    documentation = new
    {
        swagger = "/swagger",
        scalar = "/scalar/v1"
    },
    timestamp = DateTime.UtcNow
}))
.AllowAnonymous()
.ExcludeFromDescription();

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "Learning.API",
    schema = "learning",
    timestamp = DateTime.UtcNow
}))
.AllowAnonymous()
.ExcludeFromDescription();

app.MapControllers();

app.Run();

public partial class Program;
