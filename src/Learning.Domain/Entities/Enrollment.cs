using Learning.Domain.Common;
using Learning.Domain.Enums;
using Learning.Domain.Errors;
using Learning.Domain.Events;
using Learning.Domain.Exceptions;

namespace Learning.Domain.Entities;

public class Enrollment : AggregateRoot
{
    public Guid UserId { get; private set; }
    public Guid CourseId { get; private set; }
    public Course? Course { get; private set; }
    public EnrollmentStatus Status { get; private set; }
    public DateTime EnrolledAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    protected Enrollment()
    {
    }

    private Enrollment(Guid id, Guid userId, Guid courseId, DateTime nowUtc)
    {
        Id = id;
        UserId = userId;
        CourseId = courseId;
        Status = EnrollmentStatus.Active;
        EnrolledAt = nowUtc;
        UpdatedAt = nowUtc;
    }

    public static Enrollment Create(Guid userId, Guid courseId, DateTime currentUtc, Guid? id = null)
    {
        if (userId == Guid.Empty)
            throw new InvalidDomainValueException(nameof(UserId), "User ID is required.");

        if (courseId == Guid.Empty)
            throw new InvalidDomainValueException(nameof(CourseId), "Course ID is required.");

        var nowUtc = UtcDateTime.Normalize(currentUtc);
        var enrollment = new Enrollment(id ?? Guid.NewGuid(), userId, courseId, nowUtc);
        enrollment.AddDomainEvent(new StudentEnrolledEvent(enrollment.Id, userId, courseId, nowUtc));
        return enrollment;
    }

    public void Revoke(DateTime currentUtc)
    {
        if (Status == EnrollmentStatus.Revoked)
            throw new BusinessRuleException(DomainErrors.Enrollment.AlreadyRevoked);

        Status = EnrollmentStatus.Revoked;
        UpdatedAt = UtcDateTime.Normalize(currentUtc);
    }
}
