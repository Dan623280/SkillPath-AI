using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public sealed record RepairProposalReview(
    RepairProposal Proposal, RepairApproval? Decision, RepairExecution? Execution = null);
public enum RepairDecisionOutcome { Saved, Invalid, NotFound, Conflict }
public sealed record RepairDecisionResult(RepairDecisionOutcome Outcome,
    RepairProposalReview? Review = null, string? ErrorField = null, string? Error = null);

public sealed class ReviewRepairProposals(IComplaintRepository repository)
{
    public const string AuditEventType = "Decisión sobre propuesta de solución";

    public async Task<IReadOnlyList<RepairProposalReview>?> ListAsync(Guid complaintId, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(complaintId, null, cancellationToken) is null) return null;
        return await repository.ListProposalsAsync(complaintId, cancellationToken);
    }

    public async Task<RepairDecisionResult> DecideAsync(Guid complaintId, Guid proposalId, Guid administratorId,
        string decision, string? reason, CancellationToken cancellationToken,
        string? operation = null, Guid? targetCourseId = null)
    {
        if (decision is not (RepairProposal.Approved or RepairProposal.Rejected or RepairProposal.HumanReview))
            return new(RepairDecisionOutcome.Invalid, ErrorField: "decision",
                Error: "Selecciona Aprobada, Rechazada o Revisión humana.");

        var note = reason?.Trim();
        if (decision != RepairProposal.Approved && string.IsNullOrEmpty(note))
            return new(RepairDecisionOutcome.Invalid, ErrorField: "reason",
                Error: "Escribe el motivo del rechazo o de la revisión humana.");

        if (note?.Length > 2000)
            return new(RepairDecisionOutcome.Invalid, ErrorField: "reason", Error: "El motivo admite hasta 2000 caracteres.");

        if ((operation is not null || targetCourseId is not null) &&
            (decision != RepairProposal.Approved || operation != RepairOperations.DetachCourse
                || targetCourseId is null || targetCourseId == Guid.Empty))
        {
            return new(RepairDecisionOutcome.Invalid, ErrorField: "operation",
                Error: "La aprobación debe indicar una operación permitida y el curso exacto de la incidencia.");
        }

        var now = DateTimeOffset.UtcNow;
        var approval = new RepairApproval(Guid.NewGuid(), proposalId, administratorId, decision,
            string.IsNullOrEmpty(note) ? null : note, now, operation, targetCourseId);
        var audit = new AuditEvent(Guid.NewGuid(), complaintId, administratorId, AuditEventType,
            operation is null ? $"{decision} · Propuesta {proposalId}"
                : $"{decision} · Propuesta {proposalId} · {operation} · Curso {targetCourseId}", now);
        return await repository.SaveProposalDecisionAsync(complaintId, approval, audit, cancellationToken);
    }
}
