namespace ComplaintsAPI.Domain.Complaints;

public sealed record Classification(
    Guid Id,
    Guid ComplaintId,
    string Module,
    string Kind,
    string Priority,
    decimal? Confidence,
    Guid? ClassifiedByUserId,
    DateTimeOffset CreatedAt,
    string? Summary = null);

public sealed record RepairProposal(
    Guid Id,
    Guid ComplaintId,
    string Action,
    string Diagnosis,
    string Risk,
    string Evidence,
    string Status,
    int Version,
    DateTimeOffset CreatedAt,
    string? Proposal = null,
    string? Scope = null)
{
    public const string Pending = "Pendiente";
    public const string Approved = "Aprobada";
    public const string Rejected = "Rechazada";
    public const string HumanReview = "Revisión humana";

    public const string ClosedWithoutDecision = "Cerrada sin decisión";
    public const string ClosedAuditEventType = "Propuesta cerrada sin decisión";

    public static IReadOnlyList<string> BlockingStatuses { get; } = Array.AsReadOnly(new[] { Pending, Approved });
}

public sealed record RepairApproval(
    Guid Id,
    Guid RepairProposalId,
    Guid AdministratorUserId,
    string Decision,
    string? Reason,
    DateTimeOffset CreatedAt,
    string? Operation = null,
    Guid? TargetCourseId = null);

public sealed record RepairExecution(
    Guid Id,
    Guid RepairApprovalId,
    string Status,
    string? BeforeState,
    string? AfterState,
    string? Verification,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string? Operation = null,
    Guid? ExecutedByUserId = null);

public sealed record AuditEvent(
    Guid Id,
    Guid ComplaintId,
    Guid? ActorUserId,
    string EventType,
    string? Details,
    DateTimeOffset CreatedAt);
