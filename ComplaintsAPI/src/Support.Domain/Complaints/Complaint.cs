namespace ComplaintsAPI.Domain.Complaints;

public sealed record Complaint(
    Guid Id,
    string Kind,
    string Description,
    Guid? CourseId,
    string Status,
    DateTimeOffset CreatedAt,
    Guid? ReporterUserId)
{
    public static Complaint Receive(Guid reporterUserId, string kind, string description, Guid? courseId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(reporterUserId, Guid.Empty);
        return new Complaint(
            Guid.NewGuid(), kind, description, courseId, ComplaintStatuses.Received, DateTimeOffset.UtcNow, reporterUserId);
    }
}
