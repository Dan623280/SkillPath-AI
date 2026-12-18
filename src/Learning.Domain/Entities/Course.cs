using Learning.Domain.Common;
using Learning.Domain.Enums;
using Learning.Domain.Errors;
using Learning.Domain.Events;
using Learning.Domain.Exceptions;
using Learning.Domain.ValueObjects;

namespace Learning.Domain.Entities;

public class Course : AggregateRoot
{
    public const int MaxRequirementsLength = 1500;

    public Guid CategoryId { get; private set; }
    public Category? Category { get; private set; }
    public Guid TeacherId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Level { get; private set; } = "Inicial";
    public string? Requirements { get; private set; }
    public string? Icon { get; private set; }
    public CourseAccessTier AccessTier { get; private set; }
    public CourseStatus Status { get; private set; }
    public bool IsIndexedInCatalog { get; private set; }
    public DateTime? CatalogIndexedAt { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public Guid? PublishedByAdminId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private readonly List<Module> _modules = [];
    public IReadOnlyCollection<Module> Modules => _modules.AsReadOnly();

    private readonly List<Enrollment> _enrollments = [];
    public IReadOnlyCollection<Enrollment> Enrollments => _enrollments.AsReadOnly();

    protected Course()
    {
    }

    private Course(
        Guid id,
        Guid categoryId,
        Guid teacherId,
        string title,
        string slug,
        string description,
        string level,
        string? requirements,
        string? icon,
        CourseAccessTier accessTier,
        DateTime nowUtc)
    {
        Id = id;
        CategoryId = categoryId;
        TeacherId = teacherId;
        Title = title;
        Slug = slug;
        Description = description;
        Level = level;
        Requirements = requirements;
        Icon = icon;
        AccessTier = accessTier;
        Status = CourseStatus.Draft;
        IsIndexedInCatalog = false;
        CreatedAt = nowUtc;
        UpdatedAt = nowUtc;
    }

    public static Course CreateDraft(
        Guid categoryId,
        Guid teacherId,
        string title,
        string? slug,
        string description,
        string? level,
        string? requirements,
        string? icon,
        CourseAccessTier accessTier,
        DateTime currentUtc,
        Guid? id = null,
        bool raiseEvent = true)
    {
        if (categoryId == Guid.Empty)
            throw new InvalidDomainValueException(nameof(CategoryId), "Category ID is required.");

        if (teacherId == Guid.Empty)
            throw new InvalidDomainValueException(nameof(TeacherId), "Teacher ID is required.");

        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidDomainValueException(nameof(Title), "Course title is required.");

        if (title.Trim().Length > 200)
            throw new InvalidDomainValueException(nameof(Title), "Course title cannot exceed 200 characters.");

        if (string.IsNullOrWhiteSpace(description))
            throw new InvalidDomainValueException(nameof(Description), "Course description is required.");

        var normalizedRequirements = NormalizeRequirements(requirements);
        var normalizedSlug = ValueObjects.Slug.Create(string.IsNullOrWhiteSpace(slug) ? title : slug, nameof(Slug)).Value;
        var normalizedLevel = string.IsNullOrWhiteSpace(level) ? "Inicial" : level.Trim();
        var nowUtc = UtcDateTime.Normalize(currentUtc);

        var course = new Course(
            id ?? Guid.NewGuid(),
            categoryId,
            teacherId,
            title.Trim(),
            normalizedSlug,
            description.Trim(),
            normalizedLevel,
            normalizedRequirements,
            string.IsNullOrWhiteSpace(icon) ? null : icon.Trim(),
            accessTier,
            nowUtc);

        if (raiseEvent)
        {
            course.AddDomainEvent(new CourseCreatedEvent(course.Id, course.Slug, course.TeacherId, nowUtc));
        }

        return course;
    }

    public void EnsureCanBeManagedBy(Guid actorUserId, bool isAdmin)
    {
        if (isAdmin)
            return;

        if (actorUserId == Guid.Empty || TeacherId != actorUserId)
            throw new CourseOwnershipException(Id, actorUserId);
    }

    public void EnsureCanModifyCurriculum(Guid actorUserId, bool isAdmin) =>
        EnsureCanBeManagedBy(actorUserId, isAdmin);

    public void UpdateDetails(
        Guid categoryId,
        string title,
        string? slug,
        string description,
        string? level,
        string? requirements,
        string? icon,
        CourseAccessTier accessTier,
        Guid actorUserId,
        bool isAdmin,
        DateTime currentUtc)
    {
        EnsureCanModifyCurriculum(actorUserId, isAdmin);

        if (categoryId == Guid.Empty)
            throw new InvalidDomainValueException(nameof(CategoryId), "Category ID is required.");

        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidDomainValueException(nameof(Title), "Course title is required.");

        if (title.Trim().Length > 200)
            throw new InvalidDomainValueException(nameof(Title), "Course title cannot exceed 200 characters.");

        if (string.IsNullOrWhiteSpace(description))
            throw new InvalidDomainValueException(nameof(Description), "Course description is required.");

        var normalizedRequirements = NormalizeRequirements(requirements);

        CategoryId = categoryId;
        Title = title.Trim();
        Slug = ValueObjects.Slug.Create(string.IsNullOrWhiteSpace(slug) ? title : slug, nameof(Slug)).Value;
        Description = description.Trim();
        Level = string.IsNullOrWhiteSpace(level) ? Level : level.Trim();
        Requirements = normalizedRequirements;
        Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
        AccessTier = accessTier;
        UpdatedAt = UtcDateTime.Normalize(currentUtc);
    }

    public void AddModule(Module module)
    {
        if (module.CourseId != Id)
            throw new InvalidDomainValueException(nameof(Module.CourseId), "Module does not belong to this course.");

        if (_modules.Any(m => m.OrderIndex == module.OrderIndex))
            throw new DuplicateOrderException(nameof(Module), module.OrderIndex);

        EnsureModuleMethodologyValidForStatus(module.Title, module.Methodology);
        _modules.Add(module);
    }

    /// <summary>
    /// Enforces RB-12 even after publication: a published course can never contain a module
    /// with an incomplete pedagogical methodology template.
    /// </summary>
    public void EnsureModuleMethodologyValidForStatus(string moduleTitle, ModuleMethodologyTemplate methodology)
    {
        if (Status != CourseStatus.Published)
            return;

        var missingFields = methodology.GetMissingRequiredFields();
        if (missingFields.Count > 0)
        {
            var error = DomainErrors.Course.IncompleteModuleMethodology(moduleTitle, missingFields);
            throw new IncompleteCourseForPublicationException(error.Code, error.Description, missingFields);
        }
    }

    public void Publish(Guid adminUserId, DateTime currentUtc, bool raiseEvent = true)
    {
        if (adminUserId == Guid.Empty)
            throw new InvalidDomainValueException(nameof(PublishedByAdminId), "Administrator user ID is required to publish a course.");

        if (Status == CourseStatus.Published)
            throw new BusinessRuleException(DomainErrors.Course.AlreadyPublished);

        ValidatePublicationReadiness();

        var nowUtc = UtcDateTime.Normalize(currentUtc);
        Status = CourseStatus.Published;
        IsIndexedInCatalog = true;
        CatalogIndexedAt = nowUtc;
        PublishedAt = nowUtc;
        PublishedByAdminId = adminUserId;
        UpdatedAt = nowUtc;

        if (raiseEvent)
        {
            AddDomainEvent(new CoursePublishedEvent(Id, Slug, adminUserId, nowUtc));
        }
    }

    /// <summary>
    /// Idempotent catalog index repair action authorized by Support (RB-07).
    /// Only operates on already published courses and never alters publication status or permissions.
    /// </summary>
    public bool RebuildCatalogIndex(DateTime currentUtc)
    {
        if (Status != CourseStatus.Published)
            throw new BusinessRuleException(DomainErrors.Course.CatalogReindexRequiresPublished);

        var wasIndexedBefore = IsIndexedInCatalog;
        var nowUtc = UtcDateTime.Normalize(currentUtc);

        IsIndexedInCatalog = true;
        CatalogIndexedAt = nowUtc;
        UpdatedAt = nowUtc;

        AddDomainEvent(new CourseCatalogReindexedEvent(Id, wasIndexedBefore, nowUtc));
        return wasIndexedBefore;
    }

    public void MarkCatalogIndexStale(DateTime currentUtc)
    {
        if (Status != CourseStatus.Published)
            throw new BusinessRuleException(DomainErrors.Course.CatalogReindexRequiresPublished);

        IsIndexedInCatalog = false;
        UpdatedAt = UtcDateTime.Normalize(currentUtc);
    }

    public void EnsureAvailableForEnrollment()
    {
        if (Status != CourseStatus.Published)
            throw new BusinessRuleException(DomainErrors.Course.NotPublishedForEnrollment);
    }

    public void ValidatePublicationReadiness()
    {
        var reasons = new List<string>();

        if (string.IsNullOrWhiteSpace(Title))
            reasons.Add(DomainErrors.Course.MissingTitle.Description);

        var totalLessons = _modules.Sum(m => m.Lessons.Count);
        if (_modules.Count == 0 || totalLessons == 0)
            reasons.Add(DomainErrors.Course.MissingLessons.Description);

        foreach (var module in _modules.OrderBy(m => m.OrderIndex))
        {
            var missingFields = module.Methodology.GetMissingRequiredFields();
            if (missingFields.Count > 0)
            {
                reasons.Add(DomainErrors.Course.IncompleteModuleMethodology(module.Title, missingFields).Description);
            }
        }

        if (reasons.Count > 0)
        {
            var errorCode = _modules.Count == 0 || totalLessons == 0
                ? DomainErrors.Course.MissingLessons.Code
                : "Course.IncompleteModuleMethodology";

            throw new IncompleteCourseForPublicationException(
                errorCode,
                string.Join(" ", reasons),
                reasons);
        }
    }

    private static string? NormalizeRequirements(string? requirements)
    {
        if (string.IsNullOrWhiteSpace(requirements))
            return null;

        var trimmed = requirements.Trim();
        if (trimmed.Length > MaxRequirementsLength)
            throw new InvalidDomainValueException(
                nameof(Requirements),
                $"Course requirements cannot exceed {MaxRequirementsLength} characters.");

        return trimmed;
    }
}
