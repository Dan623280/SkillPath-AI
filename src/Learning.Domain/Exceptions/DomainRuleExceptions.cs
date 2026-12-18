using Learning.Domain.Errors;

namespace Learning.Domain.Exceptions;

public class BusinessRuleException : DomainException
{
    public BusinessRuleException(DomainError error)
        : base(error.Code, error.Description)
    {
    }

    public BusinessRuleException(string errorCode, string message)
        : base(errorCode, message)
    {
    }
}

public sealed class InvalidDomainValueException : DomainException
{
    public string PropertyName { get; }

    public InvalidDomainValueException(string propertyName, string message)
        : base($"Domain.Invalid{propertyName}", message)
    {
        PropertyName = propertyName;
    }
}

public sealed class CourseOwnershipException : DomainException
{
    public Guid CourseId { get; }
    public Guid ActorUserId { get; }

    public CourseOwnershipException(Guid courseId, Guid actorUserId)
        : base("Course.NotOwner", "Only the owning teacher or an administrator can manage this course (RB-02).")
    {
        CourseId = courseId;
        ActorUserId = actorUserId;
    }
}

public sealed class DuplicateEnrollmentException : DomainException
{
    public Guid UserId { get; }
    public Guid CourseId { get; }

    public DuplicateEnrollmentException(Guid userId, Guid courseId)
        : base("Enrollment.Duplicate", "The student is already enrolled in this course.")
    {
        UserId = userId;
        CourseId = courseId;
    }
}

public sealed class DuplicateOrderException : DomainException
{
    public string EntityName { get; }
    public int OrderIndex { get; }

    public DuplicateOrderException(string entityName, int orderIndex)
        : base($"{entityName}.DuplicateOrder", $"A {entityName.ToLowerInvariant()} with order index {orderIndex} already exists in this parent container.")
    {
        EntityName = entityName;
        OrderIndex = orderIndex;
    }
}

public sealed class IncompleteCourseForPublicationException : DomainException
{
    public IReadOnlyCollection<string> Reasons { get; }

    public IncompleteCourseForPublicationException(string errorCode, string message, IReadOnlyCollection<string>? reasons = null)
        : base(errorCode, message)
    {
        Reasons = reasons ?? [];
    }
}
