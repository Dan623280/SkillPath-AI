using Learning.Application.DTOs;

namespace Learning.Application.Interfaces;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryResponseDto>> GetActiveCategoriesAsync(CancellationToken cancellationToken = default);
}

public interface ICourseService
{
    Task<PagedResultDto<CourseSummaryDto>> GetCatalogAsync(
        CourseCatalogFilterDto filter,
        CurrentUserActor? actor = null,
        CancellationToken cancellationToken = default);
    Task<CourseDetailDto> GetCourseDetailAsync(Guid courseId, CurrentUserActor? actor, CancellationToken cancellationToken = default);
    Task<CourseDetailDto> CreateCourseAsync(CreateCourseRequestDto request, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<CourseDetailDto> UpdateCourseAsync(Guid courseId, UpdateCourseRequestDto request, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<CourseDetailDto> PublishCourseAsync(Guid courseId, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<TutorCourseContextDto> GetTutorCourseContextAsync(Guid courseId, CurrentUserActor? actor, bool isInternalTutorsService, CancellationToken cancellationToken = default);
    Task<CatalogReindexResponseDto> ReindexCourseCatalogAsync(
        Guid courseId,
        CatalogReindexRequestDto request,
        CurrentUserActor? actor = null,
        bool isInternalSupportService = true,
        CancellationToken cancellationToken = default);
}

public interface ICurriculumService
{
    Task<ModuleDetailDto> AddModuleAsync(Guid courseId, CreateModuleRequestDto request, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<ModuleDetailDto> UpdateModuleAsync(Guid moduleId, UpdateModuleRequestDto request, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<LessonSummaryDto> AddLessonAsync(Guid moduleId, CreateLessonRequestDto request, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<LessonSummaryDto> UpdateLessonAsync(Guid lessonId, UpdateLessonRequestDto request, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<ResourceResponseDto> AddResourceAsync(Guid lessonId, CreateResourceRequestDto request, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<ResourceResponseDto> UpdateResourceAsync(Guid resourceId, UpdateResourceRequestDto request, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<LessonContentResponseDto> GetAuthorizedLessonAsync(Guid lessonId, CurrentUserActor actor, CancellationToken cancellationToken = default);
}

public interface IEnrollmentService
{
    Task<EnrollmentResponseDto> EnrollAsync(Guid courseId, CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EnrollmentResponseDto>> GetMyEnrollmentsAsync(CurrentUserActor actor, CancellationToken cancellationToken = default);
    Task<CourseAccessResponseDto> CheckCourseAccessAsync(Guid courseId, CurrentUserActor actor, CancellationToken cancellationToken = default);
}
