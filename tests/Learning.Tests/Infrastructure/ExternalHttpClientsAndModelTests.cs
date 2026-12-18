using System.Net;
using System.Text;
using Learning.Application.Exceptions;
using Learning.Domain.Entities;
using Learning.Infrastructure.Configuration;
using Learning.Infrastructure.Persistence;
using Learning.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Learning.Tests.Infrastructure;

public sealed class ExternalHttpClientsAndModelTests
{
    [Fact]
    public async Task IdentityHttpClient_PropagatesBearerOptionalInternalKeyAndParsesActiveStatus()
    {
        var userId = Guid.NewGuid();
        string? capturedAuth = null;
        string? capturedInternalKey = null;
        string? capturedPath = null;

        var handler = new StubHttpMessageHandler(req =>
        {
            capturedAuth = req.Headers.Authorization?.ToString();
            capturedInternalKey = req.Headers.TryGetValues(IdentityHttpClient.InternalKeyHeaderName, out var vals)
                ? vals.FirstOrDefault()
                : null;
            capturedPath = req.RequestUri?.AbsolutePath;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$"""{"userId":"{{userId}}","isActive":true,"role":"Alumno"}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://identity.local:5001/") };
        var settings = Options.Create(new ExternalServicesSettings { IdentityInternalApiKey = "id-internal-secret" });
        var client = new IdentityHttpClient(httpClient, settings, NullLogger<IdentityHttpClient>.Instance);

        var status = await client.GetUserStatusAsync(userId, "test-jwt-value");

        Assert.Equal("Bearer test-jwt-value", capturedAuth);
        Assert.Equal("id-internal-secret", capturedInternalKey);
        Assert.Equal($"/api/users/{userId}/status", capturedPath);
        Assert.True(status.IsActive);
    }

    [Fact]
    public async Task IdentityHttpClient_OnServerFailure_Throws503ExternalServiceUnavailable()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://identity.local:5001/") };
        var settings = Options.Create(new ExternalServicesSettings());
        var client = new IdentityHttpClient(httpClient, settings, NullLogger<IdentityHttpClient>.Instance);

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            client.GetUserStatusAsync(Guid.NewGuid(), "jwt"));
    }

    [Fact]
    public async Task IdentityHttpClient_On404_ReturnsInactiveAccount()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://identity.local:5001/") };
        var settings = Options.Create(new ExternalServicesSettings());
        var client = new IdentityHttpClient(httpClient, settings, NullLogger<IdentityHttpClient>.Instance);

        var status = await client.GetUserStatusAsync(Guid.NewGuid(), "jwt");
        Assert.False(status.IsActive);
    }

    [Fact]
    public async Task BillingHttpClient_PropagatesBearerAndParsesPremiumAccess()
    {
        var userId = Guid.NewGuid();
        string? capturedAuth = null;

        var handler = new StubHttpMessageHandler(req =>
        {
            capturedAuth = req.Headers.Authorization?.ToString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$"""{"userId":"{{userId}}","plan":"Premium","hasPremium":true}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://billing.local:5002/") };
        var client = new BillingHttpClient(httpClient, NullLogger<BillingHttpClient>.Instance);

        var access = await client.GetSubscriptionAccessAsync(userId, "student-jwt");

        Assert.Equal("Bearer student-jwt", capturedAuth);
        Assert.True(access.HasPremium);
        Assert.Equal("Premium", access.Plan);
    }

    [Fact]
    public async Task BillingHttpClient_OnNetworkException_Throws503ExternalServiceUnavailable()
    {
        var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException("Connection refused"));
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://billing.local:5002/") };
        var client = new BillingHttpClient(httpClient, NullLogger<BillingHttpClient>.Instance);

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            client.GetSubscriptionAccessAsync(Guid.NewGuid(), "student-jwt"));
    }

    [Fact]
    public void LearningDbContext_MapsAllEntitiesSchemaSnakeCaseColumnsAndUniqueIndexes()
    {
        var options = new DbContextOptionsBuilder<LearningDbContext>()
            .UseNpgsql("Host=localhost;Database=skillpath_test;Username=postgres;Password=postgres")
            .Options;

        using var db = new LearningDbContext(options);
        var model = db.Model;

        var expectedTables = new Dictionary<Type, string>
        {
            [typeof(Category)] = "categories",
            [typeof(Course)] = "courses",
            [typeof(Module)] = "modules",
            [typeof(Lesson)] = "lessons",
            [typeof(Resource)] = "resources",
            [typeof(Enrollment)] = "enrollments"
        };

        foreach (var (clrType, tableName) in expectedTables)
        {
            var entityType = model.FindEntityType(clrType);
            Assert.NotNull(entityType);
            Assert.Equal("learning", entityType!.GetSchema());
            Assert.Equal(tableName, entityType.GetTableName());
        }

        var courseType = model.FindEntityType(typeof(Course))!;
        var requirementsProp = courseType.FindProperty(nameof(Course.Requirements));
        Assert.NotNull(requirementsProp);
        Assert.Equal("requirements", requirementsProp!.GetColumnName());
        Assert.Equal(Course.MaxRequirementsLength, requirementsProp.GetMaxLength());

        var resourceType = model.FindEntityType(typeof(Resource))!;
        var resourceUpdatedAt = resourceType.FindProperty(nameof(Resource.UpdatedAt));
        Assert.NotNull(resourceUpdatedAt);
        Assert.Equal("updated_at", resourceUpdatedAt!.GetColumnName());

        var enrollmentType = model.FindEntityType(typeof(Enrollment))!;
        Assert.Contains(enrollmentType.GetIndexes(), i => i.IsUnique && i.GetDatabaseName() == "ux_enrollments_user_id_course_id");
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }
}
