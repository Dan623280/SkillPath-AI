using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public enum RepairExecutionOutcome { Saved, AlreadyRecorded, NotFound, Conflict, InvalidContext }

public sealed record RepairExecutionResult(
    RepairExecutionOutcome Outcome, RepairExecution? Execution = null, string? ComplaintStatus = null, Guid? CourseId = null);

public sealed class ExecuteRepair(IComplaintRepository repository)
{
    public const string AuditEventType = "Ejecución de reparación registrada";
    public const int MaxResolutionContextLength = 1000;

    public Task<RepairExecutionResult> ExecuteAsync(Guid complaintId, Guid proposalId, Guid administratorId,
        CancellationToken cancellationToken, string? resolutionContext = null)
    {
        var context = resolutionContext?.Trim();
        return context?.Length > MaxResolutionContextLength
            ? Task.FromResult(new RepairExecutionResult(RepairExecutionOutcome.InvalidContext))
            : repository.ExecuteApprovedRepairAsync(complaintId, proposalId, administratorId, context, cancellationToken);
    }

    public static AuditEvent BuildAudit(Guid complaintId, Guid administratorId, RepairExecution execution, DateTimeOffset now) =>
        new(Guid.NewGuid(), complaintId, administratorId, AuditEventType,
            $"{execution.Operation} · {execution.Status} · Ejecución {execution.Id} · Aprobación {execution.RepairApprovalId}", now);
}
