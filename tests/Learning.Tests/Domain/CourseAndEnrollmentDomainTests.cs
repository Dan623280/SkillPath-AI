using Learning.Domain.Entities;
using Learning.Domain.Enums;
using Learning.Domain.Events;
using Learning.Domain.Exceptions;
using Learning.Domain.ValueObjects;

namespace Learning.Tests.Domain;

public sealed class CourseAndEnrollmentDomainTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid CategoryId = Guid.NewGuid();
    private static readonly Guid TeacherId = Guid.NewGuid();
    private static readonly Guid OtherTeacherId = Guid.NewGuid();
    private static readonly Guid AdminId = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();

    private static ModuleMethodologyTemplate CompleteMethodology() =>
        ModuleMethodologyTemplate.Create(
            "Dominar algoritmos",
            "Resumen de teoría",
            "Orientación para dudas",
            "Explica con tus palabras",
            "Resuelve el reto de carrito",
            "Criterios de rúbrica",
            "Pautas de retroalimentación",
            "Superar 75% de criterios");

    private static Course CreateReadyCourse()
    {
        var course = Course.CreateDraft(
            CategoryId,
            TeacherId,
            "Lógica de programación",
            null,
            "Curso inicial de lógica",
            "Inicial",
            "Sin conocimientos previos.",
            "{ }",
            CourseAccessTier.Gratis,
            NowUtc);

        var module = Module.Create(course.Id, "Mod 1", "Desc", 1, CompleteMethodology(), NowUtc);
        module.AddLesson(Lesson.Create(module.Id, "Algoritmos", "Obj", "Teoría", "x = 1;", "csharp", 15, 1, NowUtc));
        course.AddModule(module);
        return course;
    }

    [Fact]
    public void CreateDraft_StartsAsDraftWithRequirementsNotIndexedAndRaisesEvent()
    {
        var course = Course.CreateDraft(
            CategoryId,
            TeacherId,
            "Lógica de programación",
            null,
            "Curso inicial de lógica",
            "Inicial",
            "  Manejo básico de PC.  ",
            "{ }",
            CourseAccessTier.Gratis,
            NowUtc);

        Assert.Equal(CourseStatus.Draft, course.Status);
        Assert.False(course.IsIndexedInCatalog);
        Assert.Equal("logica-de-programacion", course.Slug);
        Assert.Equal("Manejo básico de PC.", course.Requirements);
        Assert.Contains(course.DomainEvents, e => e is CourseCreatedEvent);
    }

    [Fact]
    public void CreateDraft_RequirementsExceedingMaxLength_ThrowsInvalidDomainValueException()
    {
        var tooLong = new string('R', Course.MaxRequirementsLength + 1);

        Assert.Throws<InvalidDomainValueException>(() =>
            Course.CreateDraft(CategoryId, TeacherId, "Curso", null, "Desc", "Inicial", tooLong, null, CourseAccessTier.Gratis, NowUtc));
    }

    [Fact]
    public void EnsureCanBeManagedBy_NonOwnerTeacher_ThrowsCourseOwnershipException()
    {
        var course = Course.CreateDraft(CategoryId, TeacherId, "Curso", null, "Desc", null, null, null, CourseAccessTier.Gratis, NowUtc);

        Assert.Throws<CourseOwnershipException>(() => course.EnsureCanBeManagedBy(OtherTeacherId, isAdmin: false));
    }

    [Fact]
    public void EnsureCanBeManagedBy_OwnerOrAdmin_Succeeds()
    {
        var course = Course.CreateDraft(CategoryId, TeacherId, "Curso", null, "Desc", null, null, null, CourseAccessTier.Gratis, NowUtc);

        course.EnsureCanBeManagedBy(TeacherId, isAdmin: false);
        course.EnsureCanBeManagedBy(AdminId, isAdmin: true);
    }

    [Fact]
    public void Publish_WithoutLessons_ThrowsIncompleteCourseForPublicationException_RB03()
    {
        var course = Course.CreateDraft(CategoryId, TeacherId, "Curso vacío", null, "Desc", null, null, null, CourseAccessTier.Gratis, NowUtc);

        var ex = Assert.Throws<IncompleteCourseForPublicationException>(() => course.Publish(AdminId, NowUtc));
        Assert.Equal("Course.MissingLessons", ex.ErrorCode);
    }

    [Fact]
    public void Publish_WithIncompleteModuleMethodology_ThrowsIncompleteCourseForPublicationException_RB12()
    {
        var course = Course.CreateDraft(CategoryId, TeacherId, "Curso incompleto", null, "Desc", null, null, null, CourseAccessTier.Gratis, NowUtc);
        var incompleteTemplate = ModuleMethodologyTemplate.Create("Obj", "Teo", "", "", "", "", "", "");
        var module = Module.Create(course.Id, "Mod 1", "Desc", 1, incompleteTemplate, NowUtc);
        var lesson = Lesson.Create(module.Id, "Lección 1", "Obj", "Teoría", null, null, 15, 1, NowUtc);
        module.AddLesson(lesson);
        course.AddModule(module);

        var ex = Assert.Throws<IncompleteCourseForPublicationException>(() => course.Publish(AdminId, NowUtc));
        Assert.Equal("Course.IncompleteModuleMethodology", ex.ErrorCode);
    }

    [Fact]
    public void EnsureModuleMethodologyValidForStatus_OnPublishedCourse_RejectsIncompleteTemplate_RB12()
    {
        var course = CreateReadyCourse();
        course.Publish(AdminId, NowUtc);

        var incomplete = ModuleMethodologyTemplate.Create("Obj", "", "", "", "", "", "", "");
        var ex = Assert.Throws<IncompleteCourseForPublicationException>(() =>
            course.EnsureModuleMethodologyValidForStatus("Mod 1", incomplete));

        Assert.Equal("Course.IncompleteModuleMethodology", ex.ErrorCode);
        Assert.NotEmpty(ex.Reasons);
    }

    [Fact]
    public void Publish_WithCompleteModuleAndLesson_PublishesIndexesAndRaisesEvent()
    {
        var course = CreateReadyCourse();

        course.Publish(AdminId, NowUtc);

        Assert.Equal(CourseStatus.Published, course.Status);
        Assert.True(course.IsIndexedInCatalog);
        Assert.Equal(AdminId, course.PublishedByAdminId);
        Assert.Equal(NowUtc, course.PublishedAt);
        Assert.Contains(course.DomainEvents, e => e is CoursePublishedEvent);
    }

    [Fact]
    public void RebuildCatalogIndex_OnDraftCourse_ThrowsBusinessRuleException_RB07()
    {
        var draft = Course.CreateDraft(CategoryId, TeacherId, "Borrador", null, "Desc", null, null, null, CourseAccessTier.Gratis, NowUtc);

        var ex = Assert.Throws<BusinessRuleException>(() => draft.RebuildCatalogIndex(NowUtc));
        Assert.Equal("Course.CatalogReindexRequiresPublished", ex.ErrorCode);
        Assert.Equal(CourseStatus.Draft, draft.Status);
        Assert.False(draft.IsIndexedInCatalog);
    }

    [Fact]
    public void RebuildCatalogIndex_OnPublishedStaleCourse_RestoresIndexIdempotently()
    {
        var course = CreateReadyCourse();
        course.Publish(AdminId, NowUtc);
        course.MarkCatalogIndexStale(NowUtc.AddMinutes(5));

        Assert.False(course.IsIndexedInCatalog);

        var wasBeforeFirst = course.RebuildCatalogIndex(NowUtc.AddMinutes(10));
        var wasBeforeSecond = course.RebuildCatalogIndex(NowUtc.AddMinutes(11));

        Assert.False(wasBeforeFirst);
        Assert.True(wasBeforeSecond);
        Assert.True(course.IsIndexedInCatalog);
        Assert.Equal(CourseStatus.Published, course.Status);
    }

    [Fact]
    public void AddModule_DuplicateOrderIndex_ThrowsDuplicateOrderException()
    {
        var course = Course.CreateDraft(CategoryId, TeacherId, "Curso", null, "Desc", null, null, null, CourseAccessTier.Gratis, NowUtc);
        course.AddModule(Module.Create(course.Id, "Mod 1", "Desc", 1, CompleteMethodology(), NowUtc));

        Assert.Throws<DuplicateOrderException>(() =>
            course.AddModule(Module.Create(course.Id, "Mod 1 duplicado", "Desc", 1, CompleteMethodology(), NowUtc)));
    }

    [Fact]
    public void Resource_CreateAndUpdate_EnforcesContentForCodeValidUrlForLinkAndUpdatesTimestamp()
    {
        var lessonId = Guid.NewGuid();

        Assert.Throws<InvalidDomainValueException>(() =>
            Resource.Create(lessonId, "Sin código", ResourceType.Code, "", null, 1, NowUtc));

        Assert.Throws<InvalidDomainValueException>(() =>
            Resource.Create(lessonId, "Enlace peligroso", ResourceType.Link, null, "javascript:alert(1)", 1, NowUtc));

        var resource = Resource.Create(lessonId, "Docs", ResourceType.Link, null, "https://learn.microsoft.com/", 1, NowUtc);
        Assert.Equal("https://learn.microsoft.com/", resource.Url);
        Assert.Equal(NowUtc, resource.UpdatedAt);

        var updatedAt = NowUtc.AddHours(1);
        resource.Update("Snippet C#", ResourceType.Code, "Console.WriteLine(42);", null, 2, updatedAt);

        Assert.Equal("Snippet C#", resource.Title);
        Assert.Equal(ResourceType.Code, resource.Type);
        Assert.Equal("Console.WriteLine(42);", resource.Content);
        Assert.Null(resource.Url);
        Assert.Equal(2, resource.OrderIndex);
        Assert.Equal(updatedAt, resource.UpdatedAt);
    }

    [Fact]
    public void Enrollment_CreateAndRevoke_WorksAndRaisesEvent()
    {
        var courseId = Guid.NewGuid();
        var enrollment = Enrollment.Create(StudentId, courseId, NowUtc);

        Assert.Equal(EnrollmentStatus.Active, enrollment.Status);
        Assert.Equal(StudentId, enrollment.UserId);
        Assert.Equal(courseId, enrollment.CourseId);
        Assert.Contains(enrollment.DomainEvents, e => e is StudentEnrolledEvent);

        enrollment.Revoke(NowUtc.AddMinutes(5));
        Assert.Equal(EnrollmentStatus.Revoked, enrollment.Status);
        Assert.Throws<BusinessRuleException>(() => enrollment.Revoke(NowUtc.AddMinutes(10)));
    }

    [Fact]
    public void Category_CreateUpdateAndDeactivate_WorksAsExpected()
    {
        var category = Category.Create("Programación", null, "Desc", "</>", NowUtc);
        Assert.Equal("programacion", category.Slug);
        Assert.True(category.IsActive);

        category.Update("Inteligencia Artificial", null, "Nueva desc", "AI", true, NowUtc.AddMinutes(1));
        Assert.Equal("inteligencia-artificial", category.Slug);

        category.Deactivate(NowUtc.AddMinutes(2));
        Assert.False(category.IsActive);
        Assert.Throws<BusinessRuleException>(() => category.Deactivate(NowUtc.AddMinutes(3)));
    }
}
