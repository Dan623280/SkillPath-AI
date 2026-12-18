using Learning.Domain.Entities;
using Learning.Domain.Enums;

namespace Learning.Domain.Abstractions;

public interface ICategoryRepository : IRepository<Category>
{
    Task<IReadOnlyList<Category>> GetActiveAsync(CancellationToken cancellationToken = default);
}

public interface ICourseRepository : IRepository<Course>
{
    Task<(IReadOnlyList<Course> Items, int TotalCount)> GetCatalogAsync(
        string? search,
        Guid? categoryId,
        string? categorySlug,
        CourseAccessTier? accessTier,
        string? level,
        bool includeDrafts,
        Guid? teacherId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Course?> GetByIdWithCurriculumAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Course?> GetByIdWithCurriculumTrackedAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsBySlugAsync(string slug, Guid? excludeCourseId = null, CancellationToken cancellationToken = default);
    Task<bool> IsVisibleInPublicCatalogAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface IModuleRepository : IRepository<Module>
{
    Task<Module?> GetByIdWithCourseAndLessonsTrackedAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsOrderInCourseAsync(Guid courseId, int orderIndex, Guid? excludeModuleId = null, CancellationToken cancellationToken = default);
}

public interface ILessonRepository : IRepository<Lesson>
{
    Task<Lesson?> GetByIdWithFullContextAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Lesson?> GetByIdWithCourseTrackedAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsOrderInModuleAsync(Guid moduleId, int orderIndex, Guid? excludeLessonId = null, CancellationToken cancellationToken = default);
    Task<Resource?> GetResourceByIdWithCourseTrackedAsync(Guid resourceId, CancellationToken cancellationToken = default);
    Task<bool> ExistsResourceOrderInLessonAsync(Guid lessonId, int orderIndex, Guid? excludeResourceId = null, CancellationToken cancellationToken = default);
    Task AddResourceAsync(Resource resource, CancellationToken cancellationToken = default);
    void UpdateResource(Resource resource);
}

public interface IEnrollmentRepository : IRepository<Enrollment>
{
    Task<bool> ExistsAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default);
    Task<bool> HasActiveEnrollmentAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Enrollment>> GetByUserIdWithCourseAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<int> CountActiveByCourseIdAsync(Guid courseId, CancellationToken cancellationToken = default);
}
