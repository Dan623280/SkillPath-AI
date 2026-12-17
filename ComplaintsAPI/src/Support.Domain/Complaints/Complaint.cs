namespace ComplaintsAPI.Domain.Complaints;

public sealed record Complaint(
    Guid Id,
    string Kind,
    string Description,
    Guid? CourseId,
    string Status,
    DateTimeOffset CreatedAt,
    Guid? ReporterUserId,
    string? Title = null,
    string? AffectedFunctionality = null)
{
    public const int MaxTitleLength = 120;
    public const int MaxAffectedFunctionalityLength = 120;

    public static Complaint Receive(Guid reporterUserId, string kind, string title, string description,
        string affectedFunctionality, Guid? courseId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(reporterUserId, Guid.Empty);
        return new Complaint(
            Guid.NewGuid(), kind, description, courseId, ComplaintStatuses.Received, DateTimeOffset.UtcNow, reporterUserId,
            title, affectedFunctionality);
    }
}
