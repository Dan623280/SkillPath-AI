using FluentValidation;
using Learning.Application.DTOs;
using Learning.Application.Exceptions;
using Learning.Application.Interfaces;
using Learning.Domain.Abstractions;
using Learning.Domain.Entities;
using Learning.Domain.Enums;
using Learning.Domain.Exceptions;

namespace Learning.Application.Services;

public sealed class CurriculumService : ICurriculumService
{
    private readonly ICourseRepository _courseRepository;
    private readonly IModuleRepository _moduleRepository;
    private readonly ILessonRepository _lessonRepository;
    private readonly IEnrollmentRepository _enrollmentRepository;
    private readonly IIdentityServiceClient _identityClient;
    private readonly IBillingServiceClient _billingClient;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IValidator<CreateModuleRequestDto> _createModuleValidator;
    private readonly IValidator<UpdateModuleRequestDto> _updateModuleValidator;
    private readonly IValidator<CreateLessonRequestDto> _createLessonValidator;
    private readonly IValidator<UpdateLessonRequestDto> _updateLessonValidator;
    private readonly IValidator<CreateResourceRequestDto> _createResourceValidator;
    private readonly IValidator<UpdateResourceRequestDto> _updateResourceValidator;

    public CurriculumService(
        ICourseRepository courseRepository,
        IModuleRepository moduleRepository,
        ILessonRepository lessonRepository,
        IEnrollmentRepository enrollmentRepository,
        IIdentityServiceClient identityClient,
        IBillingServiceClient billingClient,
        IUnitOfWork unitOfWork,
        IDateTimeProvider dateTimeProvider,
        IValidator<CreateModuleRequestDto> createModuleValidator,
        IValidator<UpdateModuleRequestDto> updateModuleValidator,
        IValidator<CreateLessonRequestDto> createLessonValidator,
        IValidator<UpdateLessonRequestDto> updateLessonValidator,
        IValidator<CreateResourceRequestDto> createResourceValidator,
        IValidator<UpdateResourceRequestDto> updateResourceValidator)
    {
        _courseRepository = courseRepository;
        _moduleRepository = moduleRepository;
        _lessonRepository = lessonRepository;
        _enrollmentRepository = enrollmentRepository;
        _identityClient = identityClient;
        _billingClient = billingClient;
        _unitOfWork = unitOfWork;
        _dateTimeProvider = dateTimeProvider;
        _createModuleValidator = createModuleValidator;
        _updateModuleValidator = updateModuleValidator;
        _createLessonValidator = createLessonValidator;
        _updateLessonValidator = updateLessonValidator;
        _createResourceValidator = createResourceValidator;
        _updateResourceValidator = updateResourceValidator;
    }

    public async Task<ModuleDetailDto> AddModuleAsync(
        Guid courseId,
        CreateModuleRequestDto request,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsTeacher && !actor.IsAdmin)
            throw new ForbiddenAccessException("Only teachers and administrators can add modules.", "Module.CreateForbidden");

        await ApplicationServiceHelpers.ValidateAsync(_createModuleValidator, request, cancellationToken);
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var course = await _courseRepository.GetByIdAsync(courseId, cancellationToken)
            ?? throw new NotFoundException($"Course '{courseId}' was not found.", "Course.NotFound");

        course.EnsureCanModifyCurriculum(actor.UserId, actor.IsAdmin);

        var methodology = request.Methodology.ToDomain();
        course.EnsureModuleMethodologyValidForStatus(request.Title, methodology);

        if (await _moduleRepository.ExistsOrderInCourseAsync(courseId, request.OrderIndex, null, cancellationToken))
            throw new DuplicateOrderException(nameof(Module), request.OrderIndex);

        var module = Module.Create(
            courseId,
            request.Title,
            request.Description,
            request.OrderIndex,
            methodology,
            _dateTimeProvider.UtcNow);

        await _moduleRepository.AddAsync(module, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return module.ToDetailDto();
    }

    public async Task<ModuleDetailDto> UpdateModuleAsync(
        Guid moduleId,
        UpdateModuleRequestDto request,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsTeacher && !actor.IsAdmin)
            throw new ForbiddenAccessException("Only teachers and administrators can update modules.", "Module.EditForbidden");

        await ApplicationServiceHelpers.ValidateAsync(_updateModuleValidator, request, cancellationToken);
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var module = await _moduleRepository.GetByIdWithCourseAndLessonsTrackedAsync(moduleId, cancellationToken)
            ?? throw new NotFoundException($"Module '{moduleId}' was not found.", "Module.NotFound");

        var course = module.Course
            ?? throw new NotFoundException($"Parent course for module '{moduleId}' was not found.", "Course.NotFound");

        course.EnsureCanModifyCurriculum(actor.UserId, actor.IsAdmin);

        var methodology = request.Methodology.ToDomain();
        // RB-12 safeguard: a published course module must never be downgraded to an incomplete methodology template.
        course.EnsureModuleMethodologyValidForStatus(request.Title, methodology);

        if (await _moduleRepository.ExistsOrderInCourseAsync(module.CourseId, request.OrderIndex, moduleId, cancellationToken))
            throw new DuplicateOrderException(nameof(Module), request.OrderIndex);

        module.Update(
            request.Title,
            request.Description,
            request.OrderIndex,
            methodology,
            _dateTimeProvider.UtcNow);

        _moduleRepository.Update(module);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return module.ToDetailDto();
    }

    public async Task<LessonSummaryDto> AddLessonAsync(
        Guid moduleId,
        CreateLessonRequestDto request,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsTeacher && !actor.IsAdmin)
            throw new ForbiddenAccessException("Only teachers and administrators can add lessons.", "Lesson.CreateForbidden");

        await ApplicationServiceHelpers.ValidateAsync(_createLessonValidator, request, cancellationToken);
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var module = await _moduleRepository.GetByIdWithCourseAndLessonsTrackedAsync(moduleId, cancellationToken)
            ?? throw new NotFoundException($"Module '{moduleId}' was not found.", "Module.NotFound");

        var course = module.Course
            ?? throw new NotFoundException($"Parent course for module '{moduleId}' was not found.", "Course.NotFound");

        course.EnsureCanModifyCurriculum(actor.UserId, actor.IsAdmin);

        if (await _lessonRepository.ExistsOrderInModuleAsync(moduleId, request.OrderIndex, null, cancellationToken))
            throw new DuplicateOrderException(nameof(Lesson), request.OrderIndex);

        var lesson = Lesson.Create(
            moduleId,
            request.Title,
            request.LearningObjective,
            request.TheoryContent,
            request.CodeExample,
            request.CodeLanguage,
            request.EstimatedMinutes,
            request.OrderIndex,
            _dateTimeProvider.UtcNow);

        await _lessonRepository.AddAsync(lesson, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return lesson.ToSummaryDto();
    }

    public async Task<LessonSummaryDto> UpdateLessonAsync(
        Guid lessonId,
        UpdateLessonRequestDto request,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsTeacher && !actor.IsAdmin)
            throw new ForbiddenAccessException("Only teachers and administrators can update lessons.", "Lesson.EditForbidden");

        await ApplicationServiceHelpers.ValidateAsync(_updateLessonValidator, request, cancellationToken);
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var lesson = await _lessonRepository.GetByIdWithCourseTrackedAsync(lessonId, cancellationToken)
            ?? throw new NotFoundException($"Lesson '{lessonId}' was not found.", "Lesson.NotFound");

        var course = lesson.Module?.Course
            ?? throw new NotFoundException($"Parent course for lesson '{lessonId}' was not found.", "Course.NotFound");

        course.EnsureCanModifyCurriculum(actor.UserId, actor.IsAdmin);

        if (await _lessonRepository.ExistsOrderInModuleAsync(lesson.ModuleId, request.OrderIndex, lessonId, cancellationToken))
            throw new DuplicateOrderException(nameof(Lesson), request.OrderIndex);

        lesson.Update(
            request.Title,
            request.LearningObjective,
            request.TheoryContent,
            request.CodeExample,
            request.CodeLanguage,
            request.EstimatedMinutes,
            request.OrderIndex,
            _dateTimeProvider.UtcNow);

        _lessonRepository.Update(lesson);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return lesson.ToSummaryDto();
    }

    public async Task<ResourceResponseDto> AddResourceAsync(
        Guid lessonId,
        CreateResourceRequestDto request,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsTeacher && !actor.IsAdmin)
            throw new ForbiddenAccessException("Only teachers and administrators can add lesson resources.", "Resource.CreateForbidden");

        await ApplicationServiceHelpers.ValidateAsync(_createResourceValidator, request, cancellationToken);
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var lesson = await _lessonRepository.GetByIdWithCourseTrackedAsync(lessonId, cancellationToken)
            ?? throw new NotFoundException($"Lesson '{lessonId}' was not found.", "Lesson.NotFound");

        var course = lesson.Module?.Course
            ?? throw new NotFoundException($"Parent course for lesson '{lessonId}' was not found.", "Course.NotFound");

        course.EnsureCanModifyCurriculum(actor.UserId, actor.IsAdmin);

        if (await _lessonRepository.ExistsResourceOrderInLessonAsync(lessonId, request.OrderIndex, null, cancellationToken))
            throw new DuplicateOrderException(nameof(Resource), request.OrderIndex);

        var resourceType = Enum.Parse<ResourceType>(request.Type, ignoreCase: true);

        var resource = Resource.Create(
            lessonId,
            request.Title,
            resourceType,
            request.Content,
            request.Url,
            request.OrderIndex,
            _dateTimeProvider.UtcNow);

        await _lessonRepository.AddResourceAsync(resource, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return resource.ToDto();
    }

    public async Task<ResourceResponseDto> UpdateResourceAsync(
        Guid resourceId,
        UpdateResourceRequestDto request,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsTeacher && !actor.IsAdmin)
            throw new ForbiddenAccessException("Only teachers and administrators can edit lesson resources.", "Resource.EditForbidden");

        await ApplicationServiceHelpers.ValidateAsync(_updateResourceValidator, request, cancellationToken);
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var resource = await _lessonRepository.GetResourceByIdWithCourseTrackedAsync(resourceId, cancellationToken)
            ?? throw new NotFoundException($"Resource '{resourceId}' was not found.", "Resource.NotFound");

        var course = resource.Lesson?.Module?.Course
            ?? throw new NotFoundException($"Parent course for resource '{resourceId}' was not found.", "Course.NotFound");

        course.EnsureCanModifyCurriculum(actor.UserId, actor.IsAdmin);

        if (await _lessonRepository.ExistsResourceOrderInLessonAsync(resource.LessonId, request.OrderIndex, resourceId, cancellationToken))
            throw new DuplicateOrderException(nameof(Resource), request.OrderIndex);

        var resourceType = Enum.Parse<ResourceType>(request.Type, ignoreCase: true);

        resource.Update(
            request.Title,
            resourceType,
            request.Content,
            request.Url,
            request.OrderIndex,
            _dateTimeProvider.UtcNow);

        _lessonRepository.UpdateResource(resource);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return resource.ToDto();
    }

    public async Task<LessonContentResponseDto> GetAuthorizedLessonAsync(
        Guid lessonId,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var lesson = await _lessonRepository.GetByIdWithFullContextAsync(lessonId, cancellationToken)
            ?? throw new NotFoundException($"Lesson '{lessonId}' was not found.", "Lesson.NotFound");

        var module = lesson.Module
            ?? throw new NotFoundException($"Parent module for lesson '{lessonId}' was not found.", "Module.NotFound");

        var course = module.Course
            ?? throw new NotFoundException($"Parent course for lesson '{lessonId}' was not found.", "Course.NotFound");

        var isOwnerOrAdmin = actor.IsAdmin || (actor.IsTeacher && course.TeacherId == actor.UserId);

        if (!isOwnerOrAdmin)
        {
            if (course.Status != CourseStatus.Published)
                throw new ForbiddenAccessException("Lessons of unpublished courses are not accessible (RB-01).", "Course.NotPublished");

            var isEnrolled = await _enrollmentRepository.HasActiveEnrollmentAsync(actor.UserId, course.Id, cancellationToken);
            if (!isEnrolled)
                throw new ForbiddenAccessException("You must be enrolled in this course to access lesson content (RB-01).", "Access.EnrollmentRequired");

            if (course.AccessTier == CourseAccessTier.Premium)
            {
                var subscription = await _billingClient.GetSubscriptionAccessAsync(actor.UserId, actor.BearerToken, cancellationToken);
                if (!subscription.HasPremium)
                    throw new ForbiddenAccessException("An active Premium subscription is required to access Premium lesson content (RB-01).", "Access.PremiumRequired");
            }
        }

        return new LessonContentResponseDto(
            lesson.Id,
            course.Id,
            course.Title,
            course.AccessTier.ToString(),
            module.Id,
            module.Title,
            module.OrderIndex,
            module.Methodology.ToDto(),
            lesson.Title,
            lesson.LearningObjective,
            lesson.TheoryContent,
            lesson.CodeExample,
            lesson.CodeLanguage,
            lesson.EstimatedMinutes,
            lesson.OrderIndex,
            lesson.CreatedAt,
            lesson.UpdatedAt,
            lesson.Resources
                .OrderBy(r => r.OrderIndex)
                .Select(r => r.ToDto())
                .ToList());
    }
}
