using System.Net;
using System.Text;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Assessment.Infrastructure;
using Assessment.Infrastructure.Clients;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Assessment.Application.Tests;

public class LearningHttpClientTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(handler(request));
        }
    }

    private static LearningHttpClient CreateClient(StubHttpMessageHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://learning-api:5003/") };
        return new LearningHttpClient(http, NullLogger<LearningHttpClient>.Instance);
    }

    [Fact]
    public async Task GetCourseAccess_DeserializesRealLearningApiPayload_AndPropagatesBearerToken()
    {
        var courseId = Guid.NewGuid();
        // Contrato real de Learning.API (CourseAccessResponseDto en origin/Api-courses)
        var json = $$"""
        {
          "courseId": "{{courseId}}",
          "enrolled": true,
          "allowed": true,
          "accessTier": "Premium",
          "reason": null
        }
        """;
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });
        var client = CreateClient(handler);

        var result = await client.GetCourseAccessAsync(courseId, "jwt-from-identity");

        Assert.NotNull(result);
        Assert.Equal(courseId, result!.CourseId);
        Assert.True(result.Enrolled);
        Assert.True(result.Allowed);
        Assert.Equal($"http://learning-api:5003/api/courses/{courseId}/access", handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal("Bearer", handler.LastRequest.Headers.Authorization?.Scheme);
        Assert.Equal("jwt-from-identity", handler.LastRequest.Headers.Authorization?.Parameter);
    }

    [Fact]
    public async Task GetLesson_DeserializesRealLearningApiLessonContentPayload()
    {
        var lessonId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        var moduleId = Guid.NewGuid();
        // Contrato real de Learning.API (LessonContentResponseDto en origin/Api-courses)
        var json = $$"""
        {
          "id": "{{lessonId}}",
          "courseId": "{{courseId}}",
          "courseTitle": "C# Avanzado",
          "courseAccessTier": "Free",
          "moduleId": "{{moduleId}}",
          "moduleTitle": "Módulo 1",
          "moduleOrderIndex": 1,
          "title": "Async y Await",
          "estimatedMinutes": 20,
          "orderIndex": 1,
          "resources": []
        }
        """;
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });
        var client = CreateClient(handler);

        var result = await client.GetLessonAsync(lessonId, "jwt-from-identity");

        Assert.NotNull(result);
        Assert.Equal(lessonId, result!.Id);
        Assert.Equal(courseId, result.CourseId);
        Assert.Equal(moduleId, result.ModuleId);
        Assert.Equal($"http://learning-api:5003/api/lessons/{lessonId}", handler.LastRequest!.RequestUri!.ToString());
    }

    [Fact]
    public async Task GetCourseAccess_WhenLearningReturns404_ReturnsNull()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var result = await CreateClient(handler).GetCourseAccessAsync(Guid.NewGuid(), "token");
        Assert.Null(result);
    }

    [Fact]
    public async Task GetCourseAccess_WhenLearningReturns403_ThrowsForbidden()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            CreateClient(handler).GetCourseAccessAsync(Guid.NewGuid(), "token"));
    }

    [Fact]
    public async Task GetCourseAccess_WhenLearningReturns500_ThrowsServiceUnavailable()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            CreateClient(handler).GetCourseAccessAsync(Guid.NewGuid(), "token"));
    }

    [Fact]
    public void AddInfrastructure_BlocksMockInIntegratedEnvironments()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:AssessmentDb"] = "Host=localhost;Database=skillpath;Username=postgres;Password=postgres",
                ["Services:Learning:UseMock"] = "true"
            })
            .Build();
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() =>
            services.AddInfrastructure(config, allowLearningMock: false));
    }

    [Fact]
    public void AddInfrastructure_RegistersRealLearningHttpClient_WhenUseMockIsFalse()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:AssessmentDb"] = "Host=localhost;Database=skillpath;Username=postgres;Password=postgres",
                ["Services:Learning:UseMock"] = "false",
                ["Services:Learning:BaseUrl"] = "http://learning-api:5003"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddInfrastructure(config, allowLearningMock: false);
        using var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<ILearningServiceClient>();

        Assert.IsType<LearningHttpClient>(client);
    }
}
