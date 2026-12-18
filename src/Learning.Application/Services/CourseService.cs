using FluentValidation;
using Learning.Application.DTOs;
using Learning.Application.Exceptions;
using Learning.Application.Interfaces;
using Learning.Domain.Abstractions;
using Learning.Domain.Entities;
using Learning.Domain.Enums;
using Learning.Domain.Errors;
using Learning.Domain.Exceptions;
using Learning.Domain.ValueObjects;

namespace Learning.Application.Services;

public sealed class CourseService : ICourseService
{
    private readonly ICourseRepository _courseRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly IEnrollmentRepository _enrollmentRepository;
    private readonly IIdentityServiceClient _identityClient;
    private readonly IBillingServiceClient _billingClient;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IValidator<CreateCourseRequestDto> _createValidator;
    private readonly IValidator<UpdateCourseRequestDto> _updateValidator;
    private readonly IValidator<CatalogReindexRequestDto> _reindexValidator;

    public CourseService(
        ICourseRepository courseRepository,
        ICategoryRepository categoryRepository,
        IEnrollmentRepository enrollmentRepository,
        IIdentityServiceClient identityClient,
        IBillingServiceClient billingClient,
        IUnitOfWork unitOfWork,
        IDateTimeProvider dateTimeProvider,
        IValidator<CreateCourseRequestDto> createValidator,
        IValidator<UpdateCourseRequestDto> updateValidator,
        IValidator<CatalogReindexRequestDto> reindexValidator)
    {
        _courseRepository = courseRepository;
        _categoryRepository = categoryRepository;
        _enrollmentRepository = enrollmentRepository;
        _identityClient = identityClient;
        _billingClient = billingClient;
        _unitOfWork = unitOfWork;
        _dateTimeProvider = dateTimeProvider;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _reindexValidator = reindexValidator;
    }

    public async Task<PagedResultDto<CourseSummaryDto>> GetCatalogAsync(
        CourseCatalogFilterDto filter,
        CurrentUserActor? actor = null,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 50);

        CourseAccessTier? parsedTier = null;
        if (!string.IsNullOrWhiteSpace(filter.AccessTier))
        {
            if (!ApplicationServiceHelpers.TryParseEnumName<CourseAccessTier>(filter.AccessTier, out var tier))
            {
                throw new Exceptions.ValidationException(new Dictionary<string, string[]>
                {
                    ["accessTier"] = ["AccessTier filter must be 'Gratis' or 'Premium'."]
                });
            }

            parsedTier = tier;
        }

        Guid? teacherFilter = null;
        if (filter.IncludeDrafts)
        {
            if (actor is null)
                throw new UnauthorizedException("Authentication is required to view draft courses.", "Course.DraftsAuthRequired");

            if (!actor.IsTeacher && !actor.IsAdmin)
                throw new ForbiddenAccessException("Draft courses are hidden from students.", "Course.DraftsForbidden");

            await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);
            teacherFilter = actor.IsAdmin ? null : actor.UserId;
        }

        var (items, totalCount) = await _courseRepository.GetCatalogAsync(
            filter.Search,
            filter.CategoryId,
            filter.CategorySlug,
            parsedTier,
            filter.Level,
            filter.IncludeDrafts,
            teacherFilter,
            page,
            pageSize,
            cancellationToken);

        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        return new PagedResultDto<CourseSummaryDto>(
            items.Select(c => c.ToSummaryDto()).ToList(),
            totalCount,
            page,
            pageSize,
            totalPages);
    }

    public async Task<CourseDetailDto> GetCourseDetailAsync(
        Guid courseId,
        CurrentUserActor? actor,
        CancellationToken cancellationToken = default)
    {
        var course = await _courseRepository.GetByIdWithCurriculumAsync(courseId, cancellationToken)
            ?? throw new NotFoundException($"Course '{courseId}' was not found.", "Course.NotFound");

        var isOwnerOrAdmin = actor is not null &&
                             (actor.IsAdmin || (actor.IsTeacher && course.TeacherId == actor.UserId));

        if (course.Status != CourseStatus.Published)
        {
            if (actor is null || actor.IsStudent)
                throw new NotFoundException($"Course '{courseId}' was not found.", "Course.NotFound");

            if (!isOwnerOrAdmin)
                throw new ForbiddenAccessException("You do not have permission to view another teacher's unpublished course (RB-02).", "Course.NotOwner");
        }

        if (actor is null)
        {
            var freePublicAccess = course.Status == CourseStatus.Published && course.AccessTier == CourseAccessTier.Gratis;
            return course.ToDetailDto(
                isEnrolled: false,
                hasAccess: false,
                accessDenialReason: freePublicAccess
                    ? "Sign in and enroll to access course lessons."
                    : "Sign in with a Premium subscription and enroll to access this course.",
                includeFullMethodology: false);
        }

        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        if (isOwnerOrAdmin)
        {
            return course.ToDetailDto(
                isEnrolled: false,
                hasAccess: true,
                accessDenialReason: null,
                includeFullMethodology: true);
        }

        var isEnrolled = await _enrollmentRepository.HasActiveEnrollmentAsync(actor.UserId, course.Id, cancellationToken);
        var hasAccess = false;
        string? denialReason = null;

        if (!isEnrolled)
        {
            denialReason = "You must enroll in this course to access its lessons.";
        }
        else if (course.AccessTier == CourseAccessTier.Gratis)
        {
            hasAccess = true;
        }
        else
        {
            var subscription = await _billingClient.GetSubscriptionAccessAsync(actor.UserId, actor.BearerToken, cancellationToken);
            hasAccess = subscription.HasPremium;
            if (!hasAccess)
                denialReason = "An active Premium subscription is required to access this course (RB-01).";
        }

        return course.ToDetailDto(isEnrolled, hasAccess, denialReason, includeFullMethodology: hasAccess);
    }

    public async Task<CourseDetailDto> CreateCourseAsync(
        CreateCourseRequestDto request,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsTeacher && !actor.IsAdmin)
            throw new ForbiddenAccessException("Only teachers and administrators can create courses.", "Course.CreateForbidden");

        await ApplicationServiceHelpers.ValidateAsync(_createValidator, request, cancellationToken);
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var category = await _categoryRepository.GetByIdAsync(request.CategoryId, cancellationToken)
            ?? throw new NotFoundException($"Category '{request.CategoryId}' was not found.", "Category.NotFound");

        if (!category.IsActive)
            throw new ConflictException($"Category '{category.Name}' is inactive and cannot be assigned to new courses.", "Category.Inactive");

        var slug = Slug.Create(string.IsNullOrWhiteSpace(request.Slug) ? request.Title : request.Slug).Value;
        if (await _courseRepository.ExistsBySlugAsync(slug, null, cancellationToken))
            throw new ConflictException($"A course with slug '{slug}' already exists.", "Course.DuplicateSlug");

        var accessTier = Enum.Parse<CourseAccessTier>(request.AccessTier, ignoreCase: true);

        // Ownership protection (RB-02): teachers always own the courses they create; only admins may assign a specific teacherId.
        var ownerTeacherId = actor.IsAdmin && request.TeacherId.HasValue && request.TeacherId.Value != Guid.Empty
            ? request.TeacherId.Value
            : actor.UserId;

        var course = Course.CreateDraft(
            category.Id,
            ownerTeacherId,
            request.Title,
            slug,
            request.Description,
            request.Level,
            request.Requirements,
            request.Icon,
            accessTier,
            _dateTimeProvider.UtcNow);

        await _courseRepository.AddAsync(course, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var created = await _courseRepository.GetByIdWithCurriculumAsync(course.Id, cancellationToken) ?? course;
        return created.ToDetailDto(isEnrolled: false, hasAccess: true, accessDenialReason: null, includeFullMethodology: true);
    }

    public async Task<CourseDetailDto> UpdateCourseAsync(
        Guid courseId,
        UpdateCourseRequestDto request,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsTeacher && !actor.IsAdmin)
            throw new ForbiddenAccessException("Only teachers and administrators can edit courses.", "Course.EditForbidden");

        await ApplicationServiceHelpers.ValidateAsync(_updateValidator, request, cancellationToken);
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var course = await _courseRepository.GetByIdWithCurriculumTrackedAsync(courseId, cancellationToken)
            ?? throw new NotFoundException($"Course '{courseId}' was not found.", "Course.NotFound");

        course.EnsureCanBeManagedBy(actor.UserId, actor.IsAdmin);

        var category = await _categoryRepository.GetByIdAsync(request.CategoryId, cancellationToken)
            ?? throw new NotFoundException($"Category '{request.CategoryId}' was not found.", "Category.NotFound");

        if (!category.IsActive && category.Id != course.CategoryId)
            throw new ConflictException($"Category '{category.Name}' is inactive.", "Category.Inactive");

        var slug = Slug.Create(string.IsNullOrWhiteSpace(request.Slug) ? request.Title : request.Slug).Value;
        if (await _courseRepository.ExistsBySlugAsync(slug, courseId, cancellationToken))
            throw new ConflictException($"A course with slug '{slug}' already exists.", "Course.DuplicateSlug");

        var accessTier = Enum.Parse<CourseAccessTier>(request.AccessTier, ignoreCase: true);

        course.UpdateDetails(
            category.Id,
            request.Title,
            slug,
            request.Description,
            request.Level,
            request.Requirements,
            request.Icon,
            accessTier,
            actor.UserId,
            actor.IsAdmin,
            _dateTimeProvider.UtcNow);

        _courseRepository.Update(course);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _courseRepository.GetByIdWithCurriculumAsync(course.Id, cancellationToken) ?? course;
        return updated.ToDetailDto(isEnrolled: false, hasAccess: true, accessDenialReason: null, includeFullMethodology: true);
    }

    public async Task<CourseDetailDto> PublishCourseAsync(
        Guid courseId,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsAdmin)
            throw new ForbiddenAccessException("Only administrators can approve and publish courses.", "Course.PublishAdminRequired");

        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var course = await _courseRepository.GetByIdWithCurriculumTrackedAsync(courseId, cancellationToken)
            ?? throw new NotFoundException($"Course '{courseId}' was not found.", "Course.NotFound");

        course.Publish(actor.UserId, _dateTimeProvider.UtcNow);
        _courseRepository.Update(course);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var published = await _courseRepository.GetByIdWithCurriculumAsync(course.Id, cancellationToken) ?? course;
        return published.ToDetailDto(isEnrolled: false, hasAccess: true, accessDenialReason: null, includeFullMethodology: true);
    }

    public async Task<TutorCourseContextDto> GetTutorCourseContextAsync(
        Guid courseId,
        CurrentUserActor? actor,
        bool isInternalTutorsService,
        CancellationToken cancellationToken = default)
    {
        if (!isInternalTutorsService && actor is null)
            throw new UnauthorizedException("A valid Tutors internal service key or authorized user JWT is required.", "Tutors.AuthRequired");

        if (!isInternalTutorsService && actor is not null)
        {
            await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);
        }

        var course = await _courseRepository.GetByIdWithCurriculumAsync(courseId, cancellationToken)
            ?? throw new NotFoundException($"Course '{courseId}' was not found.", "Course.NotFound");

        // Never expose Draft courses through the Tutors API contract.
        if (course.Status != CourseStatus.Published)
            throw new BusinessRuleException(DomainErrors.Course.NotPublishedForTutors);

        if (!isInternalTutorsService && actor is not null)
        {
            var isOwnerOrAdmin = actor.IsAdmin || (actor.IsTeacher && course.TeacherId == actor.UserId);
            if (!isOwnerOrAdmin)
            {
                var isEnrolled = await _enrollmentRepository.HasActiveEnrollmentAsync(actor.UserId, course.Id, cancellationToken);
                if (!isEnrolled)
                    throw new ForbiddenAccessException("You must be enrolled in this course to retrieve tutor context (RB-01).", "Access.EnrollmentRequired");

                if (course.AccessTier == CourseAccessTier.Premium)
                {
                    var subscription = await _billingClient.GetSubscriptionAccessAsync(actor.UserId, actor.BearerToken, cancellationToken);
                    if (!subscription.HasPremium)
                        throw new ForbiddenAccessException("An active Premium subscription is required for Premium tutor context (RB-01).", "Access.PremiumRequired");
                }
            }
        }

        return course.ToTutorContextDto();
    }

    public async Task<CatalogReindexResponseDto> ReindexCourseCatalogAsync(
        Guid courseId,
        CatalogReindexRequestDto request,
        CurrentUserActor? actor = null,
        bool isInternalSupportService = true,
        CancellationToken cancellationToken = default)
    {
        if (!isInternalSupportService)
        {
            if (actor is null)
                throw new UnauthorizedException(
                    "A valid Support internal service key or Administrator Bearer JWT is required.",
                    "Support.CredentialRequired");

            if (!actor.IsAdmin)
                throw new ForbiddenAccessException(
                    "Only Support internal credentials or an Administrator can execute authorized catalog repairs (RB-07).",
                    "Support.RepairForbidden");

            await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);
        }

        await ApplicationServiceHelpers.ValidateAsync(_reindexValidator, request, cancellationToken);

        var course = await _courseRepository.GetByIdWithCurriculumTrackedAsync(courseId, cancellationToken)
            ?? throw new NotFoundException($"Course '{courseId}' was not found.", "Course.NotFound");

        var nowUtc = _dateTimeProvider.UtcNow;
        var wasIndexedBefore = course.RebuildCatalogIndex(nowUtc);

        _courseRepository.Update(course);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var visibleInCatalog = await _courseRepository.IsVisibleInPublicCatalogAsync(course.Id, cancellationToken);

        return new CatalogReindexResponseDto(
            course.Id,
            course.Title,
            course.Status.ToString(),
            wasIndexedBefore,
            course.IsIndexedInCatalog,
            visibleInCatalog,
            course.CatalogIndexedAt ?? nowUtc,
            request.ApprovalId.Trim(),
            string.IsNullOrWhiteSpace(request.TicketId) ? null : request.TicketId.Trim());
    }
}
