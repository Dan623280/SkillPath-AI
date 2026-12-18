using Learning.Application.DTOs;
using Learning.Application.Exceptions;
using Learning.Application.Interfaces;
using Learning.Domain.Abstractions;
using Learning.Domain.Entities;
using Learning.Domain.Enums;
using Learning.Domain.Exceptions;

namespace Learning.Application.Services;

public sealed class EnrollmentService : IEnrollmentService
{
    private readonly ICourseRepository _courseRepository;
    private readonly IEnrollmentRepository _enrollmentRepository;
    private readonly IIdentityServiceClient _identityClient;
    private readonly IBillingServiceClient _billingClient;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _dateTimeProvider;

    public EnrollmentService(
        ICourseRepository courseRepository,
        IEnrollmentRepository enrollmentRepository,
        IIdentityServiceClient identityClient,
        IBillingServiceClient billingClient,
        IUnitOfWork unitOfWork,
        IDateTimeProvider dateTimeProvider)
    {
        _courseRepository = courseRepository;
        _enrollmentRepository = enrollmentRepository;
        _identityClient = identityClient;
        _billingClient = billingClient;
        _unitOfWork = unitOfWork;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<EnrollmentResponseDto> EnrollAsync(
        Guid courseId,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsStudent)
            throw new ForbiddenAccessException("Only students ('Alumno') can enroll in courses.", "Enrollment.StudentRoleRequired");

        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var course = await _courseRepository.GetByIdAsync(courseId, cancellationToken)
            ?? throw new NotFoundException($"Course '{courseId}' was not found.", "Course.NotFound");

        course.EnsureAvailableForEnrollment();

        if (course.AccessTier == CourseAccessTier.Premium)
        {
            var subscription = await _billingClient.GetSubscriptionAccessAsync(actor.UserId, actor.BearerToken, cancellationToken);
            if (!subscription.HasPremium)
                throw new ForbiddenAccessException("An active Premium subscription is required to enroll in a Premium course (RB-01).", "Access.PremiumRequired");
        }

        if (await _enrollmentRepository.ExistsAsync(actor.UserId, courseId, cancellationToken))
            throw new DuplicateEnrollmentException(actor.UserId, courseId);

        var enrollment = Enrollment.Create(actor.UserId, courseId, _dateTimeProvider.UtcNow);
        await _enrollmentRepository.AddAsync(enrollment, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new EnrollmentResponseDto(
            enrollment.Id,
            enrollment.UserId,
            course.Id,
            course.Title,
            course.Slug,
            course.AccessTier.ToString(),
            enrollment.Status.ToString(),
            enrollment.EnrolledAt);
    }

    public async Task<IReadOnlyList<EnrollmentResponseDto>> GetMyEnrollmentsAsync(
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsStudent)
            throw new ForbiddenAccessException("Only students ('Alumno') can query personal enrollments.", "Enrollment.StudentRoleRequired");

        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var enrollments = await _enrollmentRepository.GetByUserIdWithCourseAsync(actor.UserId, cancellationToken);

        return enrollments.Select(e => new EnrollmentResponseDto(
            e.Id,
            e.UserId,
            e.CourseId,
            e.Course?.Title ?? string.Empty,
            e.Course?.Slug ?? string.Empty,
            e.Course?.AccessTier.ToString() ?? string.Empty,
            e.Status.ToString(),
            e.EnrolledAt)).ToList();
    }

    public async Task<CourseAccessResponseDto> CheckCourseAccessAsync(
        Guid courseId,
        CurrentUserActor actor,
        CancellationToken cancellationToken = default)
    {
        await ApplicationServiceHelpers.EnsureActiveAccountAsync(_identityClient, actor, cancellationToken);

        var course = await _courseRepository.GetByIdAsync(courseId, cancellationToken)
            ?? throw new NotFoundException($"Course '{courseId}' was not found.", "Course.NotFound");

        var isOwnerOrAdmin = actor.IsAdmin || (actor.IsTeacher && course.TeacherId == actor.UserId);
        if (isOwnerOrAdmin)
        {
            return new CourseAccessResponseDto(
                course.Id,
                Enrolled: false,
                Allowed: true,
                course.AccessTier.ToString(),
                Reason: null);
        }

        var enrolled = await _enrollmentRepository.HasActiveEnrollmentAsync(actor.UserId, course.Id, cancellationToken);

        if (course.Status != CourseStatus.Published)
        {
            return new CourseAccessResponseDto(
                course.Id,
                enrolled,
                Allowed: false,
                course.AccessTier.ToString(),
                Reason: "Course is not published.");
        }

        if (!enrolled)
        {
            return new CourseAccessResponseDto(
                course.Id,
                Enrolled: false,
                Allowed: false,
                course.AccessTier.ToString(),
                Reason: "User is not enrolled in this course.");
        }

        if (course.AccessTier == CourseAccessTier.Gratis)
        {
            return new CourseAccessResponseDto(
                course.Id,
                Enrolled: true,
                Allowed: true,
                course.AccessTier.ToString(),
                Reason: null);
        }

        var subscription = await _billingClient.GetSubscriptionAccessAsync(actor.UserId, actor.BearerToken, cancellationToken);
        return new CourseAccessResponseDto(
            course.Id,
            Enrolled: true,
            Allowed: subscription.HasPremium,
            course.AccessTier.ToString(),
            Reason: subscription.HasPremium ? null : "An active Premium subscription is required.");
    }
}
