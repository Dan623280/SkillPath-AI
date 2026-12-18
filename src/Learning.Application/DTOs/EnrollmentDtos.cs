namespace Learning.Application.DTOs;

public sealed record EnrollmentResponseDto(
    Guid Id,
    Guid UserId,
    Guid CourseId,
    string CourseTitle,
    string CourseSlug,
    string CourseAccessTier,
    string Status,
    DateTime EnrolledAt);
