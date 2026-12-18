namespace Learning.Application.DTOs;

public sealed record CourseCatalogFilterDto(
    string? Search = null,
    Guid? CategoryId = null,
    string? CategorySlug = null,
    string? AccessTier = null,
    string? Level = null,
    bool IncludeDrafts = false,
    int Page = 1,
    int PageSize = 12);

public sealed record PagedResultDto<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages);

public sealed record CreateCourseRequestDto(
    Guid CategoryId,
    string Title,
    string? Slug,
    string Description,
    string? Level,
    string? Requirements,
    string? Icon,
    string AccessTier,
    Guid? TeacherId = null);

public sealed record UpdateCourseRequestDto(
    Guid CategoryId,
    string Title,
    string? Slug,
    string Description,
    string? Level,
    string? Requirements,
    string? Icon,
    string AccessTier);

public sealed record CourseSummaryDto(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string CategorySlug,
    Guid TeacherId,
    string Title,
    string Slug,
    string Description,
    string Level,
    string? Requirements,
    string? Icon,
    string AccessTier,
    string Status,
    bool IsIndexedInCatalog,
    int ModulesCount,
    int LessonsCount,
    DateTime? PublishedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CourseDetailDto(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string CategorySlug,
    Guid TeacherId,
    string Title,
    string Slug,
    string Description,
    string Level,
    string? Requirements,
    string? Icon,
    string AccessTier,
    string Status,
    bool IsIndexedInCatalog,
    bool IsEnrolled,
    bool HasAccess,
    string? AccessDenialReason,
    DateTime? PublishedAt,
    Guid? PublishedByAdminId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<ModuleSummaryDto> Modules);

public sealed record CourseAccessResponseDto(
    Guid CourseId,
    bool Enrolled,
    bool Allowed,
    string AccessTier,
    string? Reason = null);

public sealed record TutorLessonContextDto(
    Guid LessonId,
    string Title,
    string LearningObjective,
    string TheoryContent,
    string? CodeExample,
    string? CodeLanguage,
    int EstimatedMinutes,
    int OrderIndex,
    IReadOnlyList<ResourceResponseDto> Resources);

public sealed record TutorModuleContextDto(
    Guid ModuleId,
    string Title,
    string Description,
    int OrderIndex,
    ModuleMethodologyDto Methodology,
    IReadOnlyList<TutorLessonContextDto> Lessons);

/// <summary>
/// Documented read-only contract exposing published course structure, methodology rubric,
/// lessons, and educational resources to Tutors.API (Leonela — Port 5005).
/// </summary>
public sealed record TutorCourseContextDto(
    Guid CourseId,
    string Title,
    string Slug,
    string Description,
    string Level,
    string? Requirements,
    string CategoryName,
    string AccessTier,
    DateTime? PublishedAt,
    IReadOnlyList<TutorModuleContextDto> Modules);

public sealed record CatalogReindexRequestDto(
    string ApprovalId,
    string? TicketId = null,
    string? Reason = null);

public sealed record CatalogReindexResponseDto(
    Guid CourseId,
    string CourseTitle,
    string CourseStatus,
    bool WasIndexedBefore,
    bool IsIndexedAfter,
    bool VisibleInCatalog,
    DateTime ReindexedAtUtc,
    string ApprovalId,
    string? TicketId);
