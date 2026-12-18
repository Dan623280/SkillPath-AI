using Learning.Domain.Abstractions;
using Learning.Domain.Entities;
using Learning.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Learning.Infrastructure.Persistence.Repositories;

public sealed class CategoryRepository : GenericRepository<Category>, ICategoryRepository
{
    public CategoryRepository(LearningDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Category>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);
}

public sealed class CourseRepository : GenericRepository<Course>, ICourseRepository
{
    public CourseRepository(LearningDbContext context) : base(context)
    {
    }

    public async Task<(IReadOnlyList<Course> Items, int TotalCount)> GetCatalogAsync(
        string? search,
        Guid? categoryId,
        string? categorySlug,
        CourseAccessTier? accessTier,
        string? level,
        bool includeDrafts,
        Guid? teacherId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking()
            .Include(c => c.Category)
            .Include(c => c.Modules)
                .ThenInclude(m => m.Lessons)
            .AsQueryable();

        if (!includeDrafts)
        {
            query = query.Where(c => c.Status == CourseStatus.Published && c.IsIndexedInCatalog);
        }
        else if (teacherId.HasValue)
        {
            query = query.Where(c => c.TeacherId == teacherId.Value);
        }

        if (categoryId.HasValue && categoryId.Value != Guid.Empty)
            query = query.Where(c => c.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(categorySlug))
        {
            var normalizedCategorySlug = categorySlug.Trim().ToLowerInvariant();
            query = query.Where(c => c.Category != null && c.Category.Slug == normalizedCategorySlug);
        }

        if (accessTier.HasValue)
            query = query.Where(c => c.AccessTier == accessTier.Value);

        if (!string.IsNullOrWhiteSpace(level))
        {
            var normalizedLevel = level.Trim().ToLowerInvariant();
            query = query.Where(c => c.Level.ToLower() == normalizedLevel);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(c =>
                c.Title.ToLower().Contains(term) ||
                c.Description.ToLower().Contains(term) ||
                (c.Requirements != null && c.Requirements.ToLower().Contains(term)) ||
                (c.Category != null && c.Category.Name.ToLower().Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var orderedQuery = includeDrafts
            ? query.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Title)
            : query.OrderByDescending(c => c.PublishedAt).ThenBy(c => c.Title);

        var items = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<Course?> GetByIdWithCurriculumAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Category)
            .Include(c => c.Modules.OrderBy(m => m.OrderIndex))
                .ThenInclude(m => m.Lessons.OrderBy(l => l.OrderIndex))
                    .ThenInclude(l => l.Resources.OrderBy(r => r.OrderIndex))
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<Course?> GetByIdWithCurriculumTrackedAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet
            .AsSplitQuery()
            .Include(c => c.Category)
            .Include(c => c.Modules)
                .ThenInclude(m => m.Lessons)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<bool> ExistsBySlugAsync(string slug, Guid? excludeCourseId = null, CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(c => c.Slug == slug);
        if (excludeCourseId.HasValue)
            query = query.Where(c => c.Id != excludeCourseId.Value);

        return await query.AnyAsync(cancellationToken);
    }

    public async Task<bool> IsVisibleInPublicCatalogAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .AnyAsync(c => c.Id == id && c.Status == CourseStatus.Published && c.IsIndexedInCatalog, cancellationToken);
}

public sealed class ModuleRepository : GenericRepository<Module>, IModuleRepository
{
    public ModuleRepository(LearningDbContext context) : base(context)
    {
    }

    public async Task<Module?> GetByIdWithCourseAndLessonsTrackedAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet
            .Include(m => m.Course)
            .Include(m => m.Lessons)
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public async Task<bool> ExistsOrderInCourseAsync(
        Guid courseId,
        int orderIndex,
        Guid? excludeModuleId = null,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(m => m.CourseId == courseId && m.OrderIndex == orderIndex);
        if (excludeModuleId.HasValue)
            query = query.Where(m => m.Id != excludeModuleId.Value);

        return await query.AnyAsync(cancellationToken);
    }
}

public sealed class LessonRepository : GenericRepository<Lesson>, ILessonRepository
{
    public LessonRepository(LearningDbContext context) : base(context)
    {
    }

    public async Task<Lesson?> GetByIdWithFullContextAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Include(l => l.Module)
                .ThenInclude(m => m!.Course)
            .Include(l => l.Resources.OrderBy(r => r.OrderIndex))
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<Lesson?> GetByIdWithCourseTrackedAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet
            .Include(l => l.Module)
                .ThenInclude(m => m!.Course)
            .Include(l => l.Resources)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<bool> ExistsOrderInModuleAsync(
        Guid moduleId,
        int orderIndex,
        Guid? excludeLessonId = null,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(l => l.ModuleId == moduleId && l.OrderIndex == orderIndex);
        if (excludeLessonId.HasValue)
            query = query.Where(l => l.Id != excludeLessonId.Value);

        return await query.AnyAsync(cancellationToken);
    }

    public async Task<Resource?> GetResourceByIdWithCourseTrackedAsync(Guid resourceId, CancellationToken cancellationToken = default) =>
        await Context.Resources
            .Include(r => r.Lesson)
                .ThenInclude(l => l!.Module)
                    .ThenInclude(m => m!.Course)
            .FirstOrDefaultAsync(r => r.Id == resourceId, cancellationToken);

    public async Task<bool> ExistsResourceOrderInLessonAsync(
        Guid lessonId,
        int orderIndex,
        Guid? excludeResourceId = null,
        CancellationToken cancellationToken = default)
    {
        var query = Context.Resources.AsNoTracking()
            .Where(r => r.LessonId == lessonId && r.OrderIndex == orderIndex);

        if (excludeResourceId.HasValue)
            query = query.Where(r => r.Id != excludeResourceId.Value);

        return await query.AnyAsync(cancellationToken);
    }

    public async Task AddResourceAsync(Resource resource, CancellationToken cancellationToken = default) =>
        await Context.Resources.AddAsync(resource, cancellationToken);

    public void UpdateResource(Resource resource) => Context.Resources.Update(resource);
}

public sealed class EnrollmentRepository : GenericRepository<Enrollment>, IEnrollmentRepository
{
    public EnrollmentRepository(LearningDbContext context) : base(context)
    {
    }

    public async Task<bool> ExistsAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .AnyAsync(e => e.UserId == userId && e.CourseId == courseId, cancellationToken);

    public async Task<bool> HasActiveEnrollmentAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .AnyAsync(e => e.UserId == userId && e.CourseId == courseId && e.Status == EnrollmentStatus.Active, cancellationToken);

    public async Task<IReadOnlyList<Enrollment>> GetByUserIdWithCourseAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Include(e => e.Course)
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.EnrolledAt)
            .ToListAsync(cancellationToken);

    public async Task<int> CountActiveByCourseIdAsync(Guid courseId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .CountAsync(e => e.CourseId == courseId && e.Status == EnrollmentStatus.Active, cancellationToken);
}
