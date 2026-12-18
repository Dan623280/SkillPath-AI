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

namespace Learning.Tests.Application;

public sealed class CourseServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 18, 15, 0, 0, DateTimeKind.Utc);
    private static readonly Guid CategoryId = Guid.NewGuid();
    private static readonly Guid TeacherId = Guid.NewGuid();
    private static readonly Guid OtherTeacherId = Guid.NewGuid();
    private static readonly Guid AdminId = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();

    private readonly Mock<ICourseRepository> _courseRepo = new();
    private readonly Mock<ICategoryRepository> _categoryRepo = new();
    private readonly Mock<IEnrollmentRepository> _enrollmentRepo = new();
    private readonly Mock<IIdentityServiceClient> _identityClient = new();
    private readonly Mock<IBillingServiceClient> _billingClient = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IDateTimeProvider> _clock = new();

    private CourseService CreateService()
    {
        _clock.Setup(c => c.UtcNow).Returns(NowUtc);
        _identityClient
            .Setup(i => i.GetUserStatusAsync(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, string? _, CancellationToken _) => new UserStatusDto(id, IsActive: true));

        return new CourseService(
            _courseRepo.Object,
            _categoryRepo.Object,
            _enrollmentRepo.Object,
            _identityClient.Object,
            _billingClient.Object,
            _unitOfWork.Object,
            _clock.Object,
            new CreateCourseRequestValidator(),
            new UpdateCourseRequestValidator(),
            new CatalogReindexRequestValidator());
    }

    private static Course BuildReadyDraftCourse(Guid teacherId, CourseAccessTier tier = CourseAccessTier.Gratis)
    {
        var course = Course.CreateDraft(
            CategoryId,
            teacherId,
            "Lógica de programación",
            "logica-de-programacion",
            "Descripción",
            "Inicial",
            "Manejo básico de PC.",
            null,
            tier,
            NowUtc);
        var module = Module.Create(
            course.Id,
            "Módulo 1",
            "Descripción del módulo",
            1,
            ModuleMethodologyTemplate.Create("Obj", "Teo", "Dudas", "Explicación", "Reto", "Rúbrica", "Feedback", "Avance"),
            NowUtc);
        var lesson = Lesson.Create(module.Id, "Lección 1", "Obj", "Teoría completa", "var x = 1;", "csharp", 15, 1, NowUtc);
        lesson.AddResource(Resource.Create(lesson.Id, "Guía", ResourceType.Text, "Resumen", null, 1, NowUtc));
        module.AddLesson(lesson);
        course.AddModule(module);
        return course;
    }

    [Fact]
    public async Task CreateCourse_TeacherCreatesDraftWithRequirements_NeverTrustsBodyTeacherId()
    {
        var service = CreateService();
        var activeCategory = Category.Create("Programación", "programacion", "Desc", null, NowUtc, CategoryId);

        _categoryRepo.Setup(r => r.GetByIdAsync(CategoryId, It.IsAny<CancellationToken>())).ReturnsAsync(activeCategory);
        _courseRepo.Setup(r => r.ExistsBySlugAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        Course? persisted = null;
        _courseRepo.Setup(r => r.AddAsync(It.IsAny<Course>(), It.IsAny<CancellationToken>()))
            .Callback<Course, CancellationToken>((c, _) => persisted = c)
            .Returns(Task.CompletedTask);
        _courseRepo.Setup(r => r.GetByIdWithCurriculumAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => persisted);

        var actor = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt-token");
        var request = new CreateCourseRequestDto(
            CategoryId,
            "Nuevo Curso",
            null,
            "Descripción",
            "Inicial",
            "Conocimientos básicos de lógica.",
            null,
            "Gratis",
            TeacherId: OtherTeacherId);

        var result = await service.CreateCourseAsync(request, actor);

        Assert.Equal("Draft", result.Status);
        Assert.False(result.IsIndexedInCatalog);
        Assert.Equal(TeacherId, result.TeacherId);
        Assert.Equal("Conocimientos básicos de lógica.", result.Requirements);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateCourse_ByDifferentTeacher_ThrowsCourseOwnershipException_RB02()
    {
        var service = CreateService();
        var course = BuildReadyDraftCourse(TeacherId);

        _courseRepo.Setup(r => r.GetByIdWithCurriculumTrackedAsync(course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(course);

        var otherTeacher = new CurrentUserActor(OtherTeacherId, RoleNames.Teacher, "jwt-other");
        var update = new UpdateCourseRequestDto(CategoryId, "Intento ajeno", null, "Desc", "Inicial", "Req", null, "Gratis");

        await Assert.ThrowsAsync<CourseOwnershipException>(() => service.UpdateCourseAsync(course.Id, update, otherTeacher));
    }

    [Fact]
    public async Task PublishCourse_ByStudentOrTeacher_ThrowsForbiddenAccessException()
    {
        var service = CreateService();
        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt-student");
        var teacher = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt-teacher");

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.PublishCourseAsync(Guid.NewGuid(), student));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.PublishCourseAsync(Guid.NewGuid(), teacher));
    }

    [Fact]
    public async Task PublishCourse_ByAdmin_WhenCourseReady_PublishesAndIndexes()
    {
        var service = CreateService();
        var course = BuildReadyDraftCourse(TeacherId);

        _courseRepo.Setup(r => r.GetByIdWithCurriculumTrackedAsync(course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(course);
        _courseRepo.Setup(r => r.GetByIdWithCurriculumAsync(course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(course);

        var admin = new CurrentUserActor(AdminId, RoleNames.Admin, "jwt-admin");
        var published = await service.PublishCourseAsync(course.Id, admin);

        Assert.Equal("Published", published.Status);
        Assert.True(published.IsIndexedInCatalog);
        Assert.Equal(AdminId, published.PublishedByAdminId);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetCatalog_IncludeDrafts_BlocksAnonymousAndStudents_ScopesTeacherAndAllowsAdmin()
    {
        var service = CreateService();
        var draft = BuildReadyDraftCourse(TeacherId);

        _courseRepo
            .Setup(r => r.GetCatalogAsync(null, null, null, null, null, true, TeacherId, 1, 12, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([draft], 1));
        _courseRepo
            .Setup(r => r.GetCatalogAsync(null, null, null, null, null, true, null, 1, 12, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([draft], 1));

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.GetCatalogAsync(new CourseCatalogFilterDto(IncludeDrafts: true), actor: null));

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt-student");
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetCatalogAsync(new CourseCatalogFilterDto(IncludeDrafts: true), student));

        var teacher = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt-teacher");
        var teacherResult = await service.GetCatalogAsync(new CourseCatalogFilterDto(IncludeDrafts: true), teacher);
        Assert.Single(teacherResult.Items);
        _courseRepo.Verify(r => r.GetCatalogAsync(null, null, null, null, null, true, TeacherId, 1, 12, It.IsAny<CancellationToken>()), Times.Once);

        var admin = new CurrentUserActor(AdminId, RoleNames.Admin, "jwt-admin");
        var adminResult = await service.GetCatalogAsync(new CourseCatalogFilterDto(IncludeDrafts: true), admin);
        Assert.Single(adminResult.Items);
        _courseRepo.Verify(r => r.GetCatalogAsync(null, null, null, null, null, true, null, 1, 12, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetCourseDetail_DraftCourseForPublicOrStudent_ThrowsNotFoundException()
    {
        var service = CreateService();
        var draft = BuildReadyDraftCourse(TeacherId);

        _courseRepo.Setup(r => r.GetByIdWithCurriculumAsync(draft.Id, It.IsAny<CancellationToken>())).ReturnsAsync(draft);

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetCourseDetailAsync(draft.Id, actor: null));

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt");
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetCourseDetailAsync(draft.Id, student));
    }

    [Fact]
    public async Task GetTutorCourseContext_InternalTutorsService_ReturnsFullPublishedContent()
    {
        var service = CreateService();
        var course = BuildReadyDraftCourse(TeacherId);
        course.Publish(AdminId, NowUtc);

        _courseRepo.Setup(r => r.GetByIdWithCurriculumAsync(course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(course);

        var context = await service.GetTutorCourseContextAsync(course.Id, actor: null, isInternalTutorsService: true);

        Assert.Equal(course.Id, context.CourseId);
        Assert.Equal("Manejo básico de PC.", context.Requirements);
        Assert.Single(context.Modules);
        Assert.True(context.Modules[0].Methodology.IsComplete);
        Assert.Single(context.Modules[0].Lessons);
        Assert.Equal("Teoría completa", context.Modules[0].Lessons[0].TheoryContent);
        Assert.Single(context.Modules[0].Lessons[0].Resources);
    }

    [Fact]
    public async Task GetTutorCourseContext_DraftCourse_NeverExposesContentEvenToInternalService()
    {
        var service = CreateService();
        var draft = BuildReadyDraftCourse(TeacherId);
        _courseRepo.Setup(r => r.GetByIdWithCurriculumAsync(draft.Id, It.IsAny<CancellationToken>())).ReturnsAsync(draft);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.GetTutorCourseContextAsync(draft.Id, actor: null, isInternalTutorsService: true));

        Assert.Equal("Course.NotPublishedForTutors", ex.ErrorCode);
    }

    [Fact]
    public async Task GetTutorCourseContext_FreeStudentOnPremiumCourse_ThrowsForbidden()
    {
        var service = CreateService();
        var premium = BuildReadyDraftCourse(TeacherId, CourseAccessTier.Premium);
        premium.Publish(AdminId, NowUtc);

        _courseRepo.Setup(r => r.GetByIdWithCurriculumAsync(premium.Id, It.IsAny<CancellationToken>())).ReturnsAsync(premium);
        _enrollmentRepo.Setup(r => r.HasActiveEnrollmentAsync(StudentId, premium.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _billingClient.Setup(b => b.GetSubscriptionAccessAsync(StudentId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SubscriptionAccessDto(StudentId, "Gratis", HasPremium: false));

        var student = new CurrentUserActor(StudentId, RoleNames.Student, "jwt-free");
        var ex = await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetTutorCourseContextAsync(premium.Id, student, isInternalTutorsService: false));

        Assert.Equal("Access.PremiumRequired", ex.ErrorCode);
    }

    [Fact]
    public async Task ReindexCourseCatalog_PublishedStaleCourse_RepairsAndVerifiesVisibility_RB07()
    {
        var service = CreateService();
        var course = BuildReadyDraftCourse(TeacherId);
        course.Publish(AdminId, NowUtc);
        course.MarkCatalogIndexStale(NowUtc.AddMinutes(1));

        _courseRepo.Setup(r => r.GetByIdWithCurriculumTrackedAsync(course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(course);
        _courseRepo.Setup(r => r.IsVisibleInPublicCatalogAsync(course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await service.ReindexCourseCatalogAsync(
            course.Id,
            new CatalogReindexRequestDto("APR-2026-01", "SUP-01", "Stale catalog index"));

        Assert.False(result.WasIndexedBefore);
        Assert.True(result.IsIndexedAfter);
        Assert.True(result.VisibleInCatalog);
        Assert.Equal("Published", result.CourseStatus);
        Assert.Equal("APR-2026-01", result.ApprovalId);
    }

    [Fact]
    public async Task CreateCourse_WhenIdentityAccountInactive_ThrowsForbiddenAccessException_RB09()
    {
        var service = CreateService();
        _identityClient
            .Setup(i => i.GetUserStatusAsync(TeacherId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserStatusDto(TeacherId, IsActive: false));

        var teacher = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt");
        var request = new CreateCourseRequestDto(CategoryId, "Curso", null, "Desc", "Inicial", null, null, "Gratis");

        var ex = await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.CreateCourseAsync(request, teacher));
        Assert.Equal("Auth.AccountInactive", ex.ErrorCode);
    }

    [Theory]
    [InlineData("999")]
    [InlineData("1")]
    public async Task GetCatalog_NumericAccessTierFilter_ThrowsValidationException(string numericTier)
    {
        var service = CreateService();

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetCatalogAsync(new CourseCatalogFilterDto(AccessTier: numericTier)));
    }

    [Fact]
    public async Task ReindexCourseCatalog_ByInactiveAdminJwt_ThrowsForbiddenAccessException_RB09()
    {
        var service = CreateService();
        var course = BuildReadyDraftCourse(TeacherId);
        course.Publish(AdminId, NowUtc);
        course.MarkCatalogIndexStale(NowUtc.AddMinutes(1));

        _courseRepo.Setup(r => r.GetByIdWithCurriculumTrackedAsync(course.Id, It.IsAny<CancellationToken>())).ReturnsAsync(course);
        _identityClient
            .Setup(i => i.GetUserStatusAsync(AdminId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserStatusDto(AdminId, IsActive: false));

        var inactiveAdmin = new CurrentUserActor(AdminId, RoleNames.Admin, "jwt-inactive-admin");

        var ex = await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.ReindexCourseCatalogAsync(
                course.Id,
                new CatalogReindexRequestDto("APR-2026-02", "SUP-02"),
                inactiveAdmin,
                isInternalSupportService: false));

        Assert.Equal("Auth.AccountInactive", ex.ErrorCode);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReindexCourseCatalog_ByNonAdminActorWithoutInternalKey_ThrowsForbiddenAccessException()
    {
        var service = CreateService();
        var teacher = new CurrentUserActor(TeacherId, RoleNames.Teacher, "jwt-teacher");

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.ReindexCourseCatalogAsync(
                Guid.NewGuid(),
                new CatalogReindexRequestDto("APR-2026-03"),
                teacher,
                isInternalSupportService: false));
    }
}
