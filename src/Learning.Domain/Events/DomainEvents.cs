using Learning.Domain.Common;

namespace Learning.Domain.Events;

public sealed record CourseCreatedEvent(
    Guid CourseId,
    string Slug,
    Guid TeacherId,
    DateTime OccurredOnUtc) : IDomainEvent;

public sealed record CoursePublishedEvent(
    Guid CourseId,
    string Slug,
    Guid PublishedByAdminId,
    DateTime OccurredOnUtc) : IDomainEvent;

public sealed record CourseCatalogReindexedEvent(
    Guid CourseId,
    bool WasIndexedBefore,
    DateTime OccurredOnUtc) : IDomainEvent;

public sealed record StudentEnrolledEvent(
    Guid EnrollmentId,
    Guid UserId,
    Guid CourseId,
    DateTime OccurredOnUtc) : IDomainEvent;
