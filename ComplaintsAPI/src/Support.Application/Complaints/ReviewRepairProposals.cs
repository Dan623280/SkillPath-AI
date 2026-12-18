using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public sealed record RepairProposalReview(RepairProposal Proposal, RepairApproval? Decision);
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
        string decision, string? reason, CancellationToken cancellationToken)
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

        var now = DateTimeOffset.UtcNow;
        var approval = new RepairApproval(Guid.NewGuid(), proposalId, administratorId, decision,
            string.IsNullOrEmpty(note) ? null : note, now);
        var audit = new AuditEvent(Guid.NewGuid(), complaintId, administratorId, AuditEventType,
            $"{decision} · Propuesta {proposalId}", now);
        return await repository.SaveProposalDecisionAsync(complaintId, approval, audit, cancellationToken);
    }
}
