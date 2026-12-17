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
    DateTimeOffset CreatedAt);

public sealed record RepairApproval(
    Guid Id,
    Guid RepairProposalId,
    Guid AdministratorUserId,
    string Decision,
    string? Reason,
    DateTimeOffset CreatedAt);

public sealed record RepairExecution(
    Guid Id,
    Guid RepairApprovalId,
    string Status,
    string? BeforeState,
    string? AfterState,
    string? Verification,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt);

public sealed record AuditEvent(
    Guid Id,
    Guid ComplaintId,
    Guid? ActorUserId,
    string EventType,
    string? Details,
    DateTimeOffset CreatedAt);
