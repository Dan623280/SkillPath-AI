using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Learning.API.Controllers;
using Learning.API.Middleware;
using Learning.API.Security;
using Learning.Application.DTOs;
using Learning.Application.Exceptions;
using Learning.Application.Interfaces;
using Learning.Domain.Enums;
using Learning.Domain.Exceptions;
using Learning.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Learning.Tests.API;

public sealed class GlobalExceptionHandlerAndSecurityTests
{
    private static async Task<(int StatusCode, JsonDocument Body)> InvokeHandlerAsync(Exception exception)
    {
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/courses";
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
        Assert.True(handled);

        context.Response.Body.Position = 0;
        var json = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, json);
    }

    private static AuthorizationFilterContext BuildAuthFilterContext(
        string? supportKey,
        string? tutorsKey,
        string? headerValue = null,
        ClaimsPrincipal? user = null)
    {
        var services = new ServiceCollection();
        services.Configure<ExternalServicesSettings>(opts =>
        {
            opts.InternalSupportApiKey = supportKey ?? string.Empty;
            opts.InternalTutorsApiKey = tutorsKey ?? string.Empty;
        });

        var httpContext = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider()
        };

        if (headerValue is not null)
        {
            httpContext.Request.Headers[InternalSupportAuthorizeAttribute.HeaderName] = headerValue;
        }

        if (user is not null)
        {
            httpContext.User = user;
        }

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        return new AuthorizationFilterContext(actionContext, []);
    }

    private static ClaimsPrincipal CreatePrincipal(Guid userId, string role) =>
        new(new ClaimsIdentity(
        [
            new Claim("sub", userId.ToString()),
            new Claim("role", role)
        ], "Bearer"));

    [Fact]
    public async Task GlobalExceptionHandler_MapsAllRequiredHttpStatusesToProblemDetails()
    {
        var cases = new (Exception Ex, int ExpectedStatus)[]
        {
            (new ValidationException(new Dictionary<string, string[]> { ["title"] = ["Required"] }), 400),
            (new UnauthorizedException("Invalid JWT"), 401),
            (new ForbiddenAccessException("Denied"), 403),
            (new CourseOwnershipException(Guid.NewGuid(), Guid.NewGuid()), 403),
            (new NotFoundException("Missing"), 404),
            (new DuplicateEnrollmentException(Guid.NewGuid(), Guid.NewGuid()), 409),
            (new DuplicateOrderException("Module", 1), 409),
            (new IncompleteCourseForPublicationException("Course.MissingLessons", "No lessons"), 409),
            (new ExternalServiceUnavailableException("Billing", "Down"), 503),
            (new InvalidOperationException("Internal secret connection string"), 500)
        };

        foreach (var (ex, expectedStatus) in cases)
        {
            var (status, body) = await InvokeHandlerAsync(ex);
            Assert.Equal(expectedStatus, status);
            Assert.Equal(expectedStatus, body.RootElement.GetProperty("status").GetInt32());
            Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("title").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("traceId").GetString()));

            if (expectedStatus == 500)
            {
                var detail = body.RootElement.GetProperty("detail").GetString() ?? string.Empty;
                Assert.DoesNotContain("connection string", detail, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void Controllers_EnforceExpectedRoleAndScopedAuthorizationAttributes()
    {
        var publishAttr = typeof(CoursesController).GetMethod(nameof(CoursesController.PublishCourse))!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal(RoleNames.Admin, publishAttr?.Roles);

        var enrollAttr = typeof(CoursesController).GetMethod(nameof(CoursesController.EnrollInCourse))!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal(RoleNames.Student, enrollAttr?.Roles);

        var createCourseAttr = typeof(CoursesController).GetMethod(nameof(CoursesController.CreateCourse))!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal(RoleNames.TeacherOrAdmin, createCourseAttr?.Roles);

        var updateResourceAttr = typeof(ResourcesController).GetMethod(nameof(ResourcesController.UpdateResource))!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal(RoleNames.TeacherOrAdmin, updateResourceAttr?.Roles);

        var lessonAccessAttr = typeof(LessonsController).GetMethod(nameof(LessonsController.GetAuthorizedLesson))!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal(RoleNames.AnyAuthenticated, lessonAccessAttr?.Roles);

        var tutorContextAttr = typeof(CoursesController).GetMethod(nameof(CoursesController.GetTutorCourseContext))!.GetCustomAttribute<TutorsContractAuthorizeAttribute>();
        Assert.NotNull(tutorContextAttr);

        var reindexAttr = typeof(InternalSupportController).GetMethod(nameof(InternalSupportController.ReindexCourseCatalog))!.GetCustomAttribute<InternalSupportAuthorizeAttribute>();
        Assert.NotNull(reindexAttr);

        // Verify Learning.API exposes exactly the 18 endpoints assigned to José
        var controllerTypes = typeof(CoursesController).Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .ToList();

        var endpointCount = controllerTypes
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Count(m => m.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute), false).Length > 0);

        Assert.Equal(7, controllerTypes.Count);
        Assert.Equal(18, endpointCount);
    }

    [Fact]
    public async Task InternalSupportController_PropagatesAdminActorWhenNotInternalServiceKey()
    {
        var courseId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var courseService = new Mock<ICourseService>();
        courseService
            .Setup(s => s.ReindexCourseCatalogAsync(
                courseId,
                It.IsAny<CatalogReindexRequestDto>(),
                It.Is<CurrentUserActor?>(a => a != null && a.UserId == adminId && a.IsAdmin),
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CatalogReindexResponseDto(courseId, "Curso", "Published", false, true, true, DateTime.UtcNow, "APR-1", "SUP-1"));

        var controller = new InternalSupportController(courseService.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = CreatePrincipal(adminId, RoleNames.Admin)
                }
            }
        };
        controller.HttpContext.Items[InternalSupportAuthorizeAttribute.InternalSupportItemKey] = false;

        var response = await controller.ReindexCourseCatalog(courseId, new CatalogReindexRequestDto("APR-1", "SUP-1"), CancellationToken.None);

        Assert.IsType<OkObjectResult>(response.Result);
        courseService.VerifyAll();
    }

    [Fact]
    public async Task InternalSupportAuthorize_EnforcesLeastPrivilegeAndRejectsTutorsKey()
    {
        var attr = new InternalSupportAuthorizeAttribute();

        // Valid Support key passes and flags HttpContext.Items
        var validCtx = BuildAuthFilterContext("support-secret", "tutors-secret", headerValue: "support-secret");
        await attr.OnAuthorizationAsync(validCtx);
        Assert.Equal(true, validCtx.HttpContext.Items[InternalSupportAuthorizeAttribute.InternalSupportItemKey]);

        // Tutors key MUST be rejected on Support endpoint (cross-scope least privilege)
        var crossScopeCtx = BuildAuthFilterContext("support-secret", "tutors-secret", headerValue: "tutors-secret");
        await Assert.ThrowsAsync<UnauthorizedException>(() => attr.OnAuthorizationAsync(crossScopeCtx));

        // Admin JWT passes with internal flag = false
        var adminCtx = BuildAuthFilterContext("support-secret", "tutors-secret", user: CreatePrincipal(Guid.NewGuid(), RoleNames.Admin));
        await attr.OnAuthorizationAsync(adminCtx);
        Assert.Equal(false, adminCtx.HttpContext.Items[InternalSupportAuthorizeAttribute.InternalSupportItemKey]);

        // Student JWT rejected with 403
        var studentCtx = BuildAuthFilterContext("support-secret", "tutors-secret", user: CreatePrincipal(Guid.NewGuid(), RoleNames.Student));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => attr.OnAuthorizationAsync(studentCtx));

        // Anonymous rejected with 401
        var anonCtx = BuildAuthFilterContext("support-secret", "tutors-secret");
        await Assert.ThrowsAsync<UnauthorizedException>(() => attr.OnAuthorizationAsync(anonCtx));
    }

    [Fact]
    public async Task TutorsContractAuthorize_EnforcesLeastPrivilegeAndRejectsSupportKey()
    {
        var attr = new TutorsContractAuthorizeAttribute();

        // Valid Tutors key passes and flags HttpContext.Items
        var validCtx = BuildAuthFilterContext("support-secret", "tutors-secret", headerValue: "tutors-secret");
        await attr.OnAuthorizationAsync(validCtx);
        Assert.Equal(true, validCtx.HttpContext.Items[TutorsContractAuthorizeAttribute.InternalTutorsItemKey]);

        // Support key MUST be rejected on Tutors endpoint (least privilege)
        var crossScopeCtx = BuildAuthFilterContext("support-secret", "tutors-secret", headerValue: "support-secret");
        await Assert.ThrowsAsync<UnauthorizedException>(() => attr.OnAuthorizationAsync(crossScopeCtx));

        // Authenticated JWT passes with internal flag = false
        var studentCtx = BuildAuthFilterContext("support-secret", "tutors-secret", user: CreatePrincipal(Guid.NewGuid(), RoleNames.Student));
        await attr.OnAuthorizationAsync(studentCtx);
        Assert.Equal(false, studentCtx.HttpContext.Items[TutorsContractAuthorizeAttribute.InternalTutorsItemKey]);

        // Anonymous rejected with 401
        var anonCtx = BuildAuthFilterContext("support-secret", "tutors-secret");
        await Assert.ThrowsAsync<UnauthorizedException>(() => attr.OnAuthorizationAsync(anonCtx));
    }

    [Fact]
    public void ClaimsPrincipalExtensions_ExtractsValidActorAndRejectsInvalidClaims()
    {
        var userId = Guid.NewGuid();
        var validContext = new DefaultHttpContext
        {
            User = CreatePrincipal(userId, RoleNames.Teacher)
        };
        validContext.Request.Headers.Authorization = "Bearer sample-jwt-token";

        var actor = validContext.GetRequiredActor();
        Assert.Equal(userId, actor.UserId);
        Assert.True(actor.IsTeacher);
        Assert.Equal("sample-jwt-token", actor.BearerToken);

        var badSubContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "not-a-guid"), new Claim("role", RoleNames.Student)], "Bearer"))
        };
        Assert.Throws<UnauthorizedException>(() => badSubContext.GetRequiredActor());

        var badRoleContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", userId.ToString()), new Claim("role", "SuperRoot")], "Bearer"))
        };
        Assert.Throws<ForbiddenAccessException>(() => badRoleContext.GetRequiredActor());
    }
}
