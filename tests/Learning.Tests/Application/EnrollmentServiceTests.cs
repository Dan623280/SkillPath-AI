using Learning.Application.DTOs;
using Learning.Application.Exceptions;
using Learning.Application.Interfaces;
using Learning.Application.Services;
using Learning.Domain.Abstractions;
using Learning.Domain.Entities;
using Learning.Domain.Enums;
using Learning.Domain.Exceptions;
using Learning.Domain.ValueObjects;
using Moq;

namespace Learning.Tests.Application;

public sealed class EnrollmentServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 18, 17, 0, 0, DateTimeKind.Utc);
    private static readonly Guid CategoryId = Guid.NewGuid();
    private static readonly Guid TeacherId = Guid.NewGuid();
    private static readonly Guid AdminId = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();

    private readonly Mock<ICourseRepository> _courseRepo = new();
    private readonly Mock<IEnrollmentRepository> _enrollmentRepo = new();
    private readonly Mock<IIdentityServiceClient> _identityClient = new();
    private readonly Mock<IBillingServiceClient> _billingClient = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IDateTimeProvider> _clock = new();

    private EnrollmentService CreateService()
    {
        _clock.Setup(c => c.UtcNow).Returns(NowUtc);
        _identityClient
            .Setup(i => i.GetUserStatusAsync(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, string? _, CancellationToken _) => new UserStatusDto(id, IsActive: true));

        return new EnrollmentService(
            _courseRepo.Object,
            _enrollmentRepo.Object,
            _identityClient.Object,
            _billingClient.Object,
            _unitOfWork.Object,
            _clock.Object);
    }

    private static Course BuildCourse(CourseAccessTier tier, bool published)
    {
        var course = Course.CreateDraft(CategoryId, TeacherId, "Curso", "curso", "Desc", "Inicial", "Sin requisitos.", null, tier, NowUtc);
        if (published)
        {
            var mod = Module.Create(
                course.Id,
                "Mod 1",
                "Desc",
                1,
                ModuleMethodologyTemplate.Create("O", "T", "D", "E", "C", "R", "F", "A"),
                NowUtc);
            mod.AddLesson(Lesson.Create(mod.Id, "L1", "Obj", "Teo", null, null, 15, 1, NowUtc));
            course.AddModule(mod);
            course.Publish(AdminId, NowUtc);
        }

        return course;
    }

    [Fact]
    public async Task Enroll_GratisPublishedCourse_SucceedsOnceAndPreventsDuplicates()
    {
        var service = CreateService();
        var course = BuildCourse(CourseAccessTier.Gratis, published: true);

        _courseRepo.Setup(r => r.GetByIdAsync(course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(course);
        _enrollmentRepo.SetupSequence(r => r.ExistsAsync(StudentId, course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false)
            .ReturnsAsync(true);

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt");

        var first = await service.EnrollAsync(course.Id, student);
        Assert.Equal(course.Id, first.CourseId);
        Assert.Equal("Active", first.Status);

        await Assert.ThrowsAsync<DuplicateEnrollmentException>(() => service.EnrollAsync(course.Id, student));
    }

    [Fact]
    public async Task Enroll_DraftCourse_ThrowsBusinessRuleException()
    {
        var service = CreateService();
        var draft = BuildCourse(CourseAccessTier.Gratis, published: false);

        _courseRepo.Setup(r => r.GetByIdAsync(draft.Id, It.IsAny<CancellationToken>())).ReturnsAsync(draft);

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt");
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.EnrollAsync(draft.Id, student));
        Assert.Equal("Course.NotPublished", ex.ErrorCode);
    }

    [Fact]
    public async Task Enroll_PremiumCourseWithoutPremiumPlan_ThrowsForbidden_RB01()
    {
        var service = CreateService();
        var premiumCourse = BuildCourse(CourseAccessTier.Premium, published: true);

        _courseRepo.Setup(r => r.GetByIdAsync(premiumCourse.Id, It.IsAny<CancellationToken>())).ReturnsAsync(premiumCourse);
        _billingClient.Setup(b => b.GetSubscriptionAccessAsync(StudentId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SubscriptionAccessDto(StudentId, "Gratis", HasPremium: false));

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt-free");
        var ex = await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.EnrollAsync(premiumCourse.Id, student));
        Assert.Equal("Access.PremiumRequired", ex.ErrorCode);
    }

    [Fact]
    public async Task CheckCourseAccess_EnrolledFreeStudentOnPremiumCourse_ReturnsEnrolledTrueAllowedFalse()
    {
        // Mirrors RB-11: student cancelled Premium -> keeps enrollment & progress, but Premium access is denied.
        var service = CreateService();
        var premiumCourse = BuildCourse(CourseAccessTier.Premium, published: true);

        _courseRepo.Setup(r => r.GetByIdAsync(premiumCourse.Id, It.IsAny<CancellationToken>())).ReturnsAsync(premiumCourse);
        _enrollmentRepo.Setup(r => r.HasActiveEnrollmentAsync(StudentId, premiumCourse.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _billingClient.Setup(b => b.GetSubscriptionAccessAsync(StudentId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SubscriptionAccessDto(StudentId, "Gratis", HasPremium: false));

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt");
        var access = await service.CheckCourseAccessAsync(premiumCourse.Id, student);

        Assert.Equal(premiumCourse.Id, access.CourseId);
        Assert.True(access.Enrolled);
        Assert.False(access.Allowed);
        Assert.Equal("Premium", access.AccessTier);
    }

    [Fact]
    public async Task CheckCourseAccess_EnrolledPremiumStudent_ReturnsEnrolledTrueAllowedTrue()
    {
        var service = CreateService();
        var premiumCourse = BuildCourse(CourseAccessTier.Premium, published: true);

        _courseRepo.Setup(r => r.GetByIdAsync(premiumCourse.Id, It.IsAny<CancellationToken>())).ReturnsAsync(premiumCourse);
        _enrollmentRepo.Setup(r => r.HasActiveEnrollmentAsync(StudentId, premiumCourse.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _billingClient.Setup(b => b.GetSubscriptionAccessAsync(StudentId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SubscriptionAccessDto(StudentId, "Premium", HasPremium: true));

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt-premium");
        var access = await service.CheckCourseAccessAsync(premiumCourse.Id, student);

        Assert.True(access.Enrolled);
        Assert.True(access.Allowed);
        Assert.Null(access.Reason);
    }
}
