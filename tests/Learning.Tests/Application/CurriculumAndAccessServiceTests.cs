using System.Reflection;
using Learning.Application.DTOs;
using Learning.Application.Exceptions;
using Learning.Application.Interfaces;
using Learning.Application.Services;
using Learning.Application.Validators;
using Learning.Domain.Abstractions;
using Learning.Domain.Entities;
using Learning.Domain.Enums;
using Learning.Domain.Exceptions;
using Learning.Domain.ValueObjects;
using Moq;
using LearningModule = Learning.Domain.Entities.Module;

namespace Learning.Tests.Application;

public sealed class CurriculumAndAccessServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 18, 16, 0, 0, DateTimeKind.Utc);
    private static readonly Guid CategoryId = Guid.NewGuid();
    private static readonly Guid TeacherId = Guid.NewGuid();
    private static readonly Guid OtherTeacherId = Guid.NewGuid();
    private static readonly Guid AdminId = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();

    private readonly Mock<ICourseRepository> _courseRepo = new();
    private readonly Mock<IModuleRepository> _moduleRepo = new();
    private readonly Mock<ILessonRepository> _lessonRepo = new();
    private readonly Mock<IEnrollmentRepository> _enrollmentRepo = new();
    private readonly Mock<IIdentityServiceClient> _identityClient = new();
    private readonly Mock<IBillingServiceClient> _billingClient = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IDateTimeProvider> _clock = new();

    private CurriculumService CreateService()
    {
        _clock.Setup(c => c.UtcNow).Returns(NowUtc);
        _identityClient
            .Setup(i => i.GetUserStatusAsync(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, string? _, CancellationToken _) => new UserStatusDto(id, IsActive: true));

        return new CurriculumService(
            _courseRepo.Object,
            _moduleRepo.Object,
            _lessonRepo.Object,
            _enrollmentRepo.Object,
            _identityClient.Object,
            _billingClient.Object,
            _unitOfWork.Object,
            _clock.Object,
            new CreateModuleRequestValidator(),
            new UpdateModuleRequestValidator(),
            new CreateLessonRequestValidator(),
            new UpdateLessonRequestValidator(),
            new CreateResourceRequestValidator(),
            new UpdateResourceRequestValidator());
    }

    private static (Course Course, LearningModule Module, Lesson Lesson, Resource Resource) BuildLessonGraph(
        CourseAccessTier tier,
        bool publish)
    {
        var course = Course.CreateDraft(CategoryId, TeacherId, "Curso Demo", "curso-demo", "Desc", "Inicial", "Sin requisitos.", null, tier, NowUtc);
        var module = LearningModule.Create(
            course.Id,
            "Módulo 1",
            "Desc",
            1,
            ModuleMethodologyTemplate.Create("Obj", "Teo", "Dudas", "Exp", "Reto", "Rub", "Feed", "Avance"),
            NowUtc);
        var lesson = Lesson.Create(module.Id, "Lección 1", "Objetivo", "Teoría completa", "var x = 1;", "csharp", 20, 1, NowUtc);
        var resource = Resource.Create(lesson.Id, "Recurso texto", ResourceType.Text, "Notas", null, 1, NowUtc);
        lesson.AddResource(resource);

        module.AddLesson(lesson);
        course.AddModule(module);

        if (publish)
            course.Publish(AdminId, NowUtc);

        WireNavigations(course, module, lesson, resource);
        return (course, module, lesson, resource);
    }

    private static void WireNavigations(Course course, LearningModule module, Lesson? lesson = null, Resource? resource = null)
    {
        typeof(LearningModule).GetProperty(nameof(LearningModule.Course), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(module, course);
        if (lesson is not null)
        {
            typeof(Lesson).GetProperty(nameof(Lesson.Module), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .SetValue(lesson, module);
        }

        if (resource is not null && lesson is not null)
        {
            typeof(Resource).GetProperty(nameof(Resource.Lesson), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .SetValue(resource, lesson);
        }
    }

    [Fact]
    public async Task GetAuthorizedLesson_FreeStudentOnPremiumCourse_ThrowsForbidden_RB01()
    {
        var service = CreateService();
        var (course, _, lesson, _) = BuildLessonGraph(CourseAccessTier.Premium, publish: true);

        _lessonRepo.Setup(r => r.GetByIdWithFullContextAsync(lesson.Id, It.IsAny<CancellationToken>())).ReturnsAsync(lesson);
        _enrollmentRepo.Setup(r => r.HasActiveEnrollmentAsync(StudentId, course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _billingClient.Setup(b => b.GetSubscriptionAccessAsync(StudentId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SubscriptionAccessDto(StudentId, "Gratis", HasPremium: false));

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt-free");
        var ex = await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.GetAuthorizedLessonAsync(lesson.Id, student));
        Assert.Equal("Access.PremiumRequired", ex.ErrorCode);
    }

    [Fact]
    public async Task GetAuthorizedLesson_PremiumEnrolledStudentOnPremiumCourse_ReturnsFullContentAndMethodology()
    {
        var service = CreateService();
        var (course, module, lesson, _) = BuildLessonGraph(CourseAccessTier.Premium, publish: true);

        _lessonRepo.Setup(r => r.GetByIdWithFullContextAsync(lesson.Id, It.IsAny<CancellationToken>())).ReturnsAsync(lesson);
        _enrollmentRepo.Setup(r => r.HasActiveEnrollmentAsync(StudentId, course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _billingClient.Setup(b => b.GetSubscriptionAccessAsync(StudentId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SubscriptionAccessDto(StudentId, "Premium", HasPremium: true));

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt-premium");
        var content = await service.GetAuthorizedLessonAsync(lesson.Id, student);

        Assert.Equal(lesson.Id, content.Id);
        Assert.Equal(course.Id, content.CourseId);
        Assert.Equal(module.Id, content.ModuleId);
        Assert.Equal("Teoría completa", content.TheoryContent);
        Assert.True(content.ModuleMethodology.IsComplete);
        Assert.Single(content.Resources);
    }

    [Fact]
    public async Task GetAuthorizedLesson_NotEnrolledStudent_ThrowsForbidden()
    {
        var service = CreateService();
        var (course, _, lesson, _) = BuildLessonGraph(CourseAccessTier.Gratis, publish: true);

        _lessonRepo.Setup(r => r.GetByIdWithFullContextAsync(lesson.Id, It.IsAny<CancellationToken>())).ReturnsAsync(lesson);
        _enrollmentRepo.Setup(r => r.HasActiveEnrollmentAsync(StudentId, course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt");
        var ex = await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.GetAuthorizedLessonAsync(lesson.Id, student));
        Assert.Equal("Access.EnrollmentRequired", ex.ErrorCode);
    }

    [Fact]
    public async Task GetAuthorizedLesson_OwningTeacherOnDraft_SucceedsWithoutEnrollment()
    {
        var service = CreateService();
        var (_, _, lesson, _) = BuildLessonGraph(CourseAccessTier.Premium, publish: false);

        _lessonRepo.Setup(r => r.GetByIdWithFullContextAsync(lesson.Id, It.IsAny<CancellationToken>())).ReturnsAsync(lesson);

        var teacher = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt-teacher");
        var content = await service.GetAuthorizedLessonAsync(lesson.Id, teacher);

        Assert.Equal(lesson.Id, content.Id);
        _billingClient.Verify(b => b.GetSubscriptionAccessAsync(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetAuthorizedLesson_WhenBillingUnavailable_Propagates503FailClosed()
    {
        var service = CreateService();
        var (course, _, lesson, _) = BuildLessonGraph(CourseAccessTier.Premium, publish: true);

        _lessonRepo.Setup(r => r.GetByIdWithFullContextAsync(lesson.Id, It.IsAny<CancellationToken>())).ReturnsAsync(lesson);
        _enrollmentRepo.Setup(r => r.HasActiveEnrollmentAsync(StudentId, course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _billingClient.Setup(b => b.GetSubscriptionAccessAsync(StudentId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ExternalServiceUnavailableException("Billing", "Billing down"));

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt");
        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() => service.GetAuthorizedLessonAsync(lesson.Id, student));
    }

    [Fact]
    public async Task AddModule_DuplicateOrderIndex_ThrowsDuplicateOrderException()
    {
        var service = CreateService();
        var course = Course.CreateDraft(CategoryId, TeacherId, "Curso", "curso", "Desc", "Inicial", null, null, CourseAccessTier.Gratis, NowUtc);

        _courseRepo.Setup(r => r.GetByIdAsync(course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(course);
        _moduleRepo.Setup(r => r.ExistsOrderInCourseAsync(course.Id, 1, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var teacher = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt");
        var request = new CreateModuleRequestDto(
            "Módulo duplicado",
            "Desc",
            1,
            new ModuleMethodologyDto("O", "T", "D", "E", "C", "R", "F", "A"));

        await Assert.ThrowsAsync<DuplicateOrderException>(() => service.AddModuleAsync(course.Id, request, teacher));
    }

    [Fact]
    public async Task UpdateModule_OnPublishedCourseWithIncompleteMethodology_ThrowsIncompleteException_RB12()
    {
        var service = CreateService();
        var (_, module, _, _) = BuildLessonGraph(CourseAccessTier.Gratis, publish: true);

        _moduleRepo.Setup(r => r.GetByIdWithCourseAndLessonsTrackedAsync(module.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(module);

        var teacher = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt");
        var downgradeRequest = new UpdateModuleRequestDto(
            "Módulo 1 editado",
            "Desc",
            1,
            new ModuleMethodologyDto("Obj", "", "", "", "", "", "", ""));

        var ex = await Assert.ThrowsAsync<IncompleteCourseForPublicationException>(() =>
            service.UpdateModuleAsync(module.Id, downgradeRequest, teacher));

        Assert.Equal("Course.IncompleteModuleMethodology", ex.ErrorCode);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddModule_OnPublishedCourseWithIncompleteMethodology_ThrowsIncompleteException_RB12()
    {
        var service = CreateService();
        var (course, _, _, _) = BuildLessonGraph(CourseAccessTier.Gratis, publish: true);

        _courseRepo.Setup(r => r.GetByIdAsync(course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(course);

        var teacher = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt");
        var incompleteReq = new CreateModuleRequestDto(
            "Módulo 2 incompleto",
            "Desc",
            2,
            new ModuleMethodologyDto("Obj", "Teo", "", "", "", "", "", ""));

        var ex = await Assert.ThrowsAsync<IncompleteCourseForPublicationException>(() =>
            service.AddModuleAsync(course.Id, incompleteReq, teacher));

        Assert.Equal("Course.IncompleteModuleMethodology", ex.ErrorCode);
    }

    [Fact]
    public async Task UpdateResource_ByOwningTeacher_SucceedsAndChecksDuplicates()
    {
        var service = CreateService();
        var (_, _, lesson, resource) = BuildLessonGraph(CourseAccessTier.Gratis, publish: false);

        _lessonRepo.Setup(r => r.GetResourceByIdWithCourseTrackedAsync(resource.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(resource);
        _lessonRepo.Setup(r => r.ExistsResourceOrderInLessonAsync(lesson.Id, 2, resource.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var teacher = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt");
        var updated = await service.UpdateResourceAsync(
            resource.Id,
            new UpdateResourceRequestDto("Docs oficiales", "Link", null, "https://learn.microsoft.com/dotnet/", 2),
            teacher);

        Assert.Equal("Docs oficiales", updated.Title);
        Assert.Equal("Link", updated.Type);
        Assert.Equal(2, updated.OrderIndex);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddLesson_ByNonOwningTeacher_ThrowsCourseOwnershipException_RB02()
    {
        var service = CreateService();
        var (_, module, _, _) = BuildLessonGraph(CourseAccessTier.Gratis, publish: false);

        _moduleRepo.Setup(r => r.GetByIdWithCourseAndLessonsTrackedAsync(module.Id, It.IsAny<CancellationToken>())).ReturnsAsync(module);

        var otherTeacher = new CurrentUserActor(OtherTeacherId, RoleNames.Teacher, "jwt");
        var request = new CreateLessonRequestDto("Lección 2", "Obj", "Teoría", null, null, 10, 2);

        await Assert.ThrowsAsync<CourseOwnershipException>(() => service.AddLessonAsync(module.Id, request, otherTeacher));
    }
}
