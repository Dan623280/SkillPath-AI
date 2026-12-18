using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public enum ProposalOutcome { Saved, NotFound, Conflict, Unavailable }

public sealed record ProposalResult(ProposalOutcome Outcome, RepairProposal? Proposal = null);

public sealed class GenerateRepairProposal(IComplaintRepository repository, IRepairProposer? proposer = null)
{
    public const string AuditEventType = "Propuesta de solución generada";
    private const int MinimumEvidenceLength = 10;

    public async Task<ProposalResult> ExecuteAsync(Guid id, Guid administratorId, CancellationToken cancellationToken)
    {
        var complaint = await repository.FindAsync(id, null, cancellationToken);
        if (complaint is null)
        {
            return new(ProposalOutcome.NotFound);
        }

        if (complaint.Status != ComplaintStatuses.InProgress ||
            await repository.HasBlockingProposalAsync(id, cancellationToken))
        {
            return new(ProposalOutcome.Conflict);
        }

        var report = new RepairReport(complaint.Title, complaint.AffectedFunctionality, complaint.Description);
        var suggestion = proposer is null ? null : await proposer.ProposeAsync(report, cancellationToken);
        if (suggestion is null || !IsValid(suggestion, report))
        {
            return new(ProposalOutcome.Unavailable);
        }

        var now = DateTimeOffset.UtcNow;
        var proposal = new RepairProposal(Guid.NewGuid(), id, "Propuesta de solución IA",
            suggestion.Diagnosis.Trim(), suggestion.Risk.Trim(), suggestion.Evidence.Trim(), RepairProposal.Pending,
            0, now, suggestion.Proposal.Trim(), suggestion.Scope.Trim());
        var audit = new AuditEvent(Guid.NewGuid(), id, administratorId, AuditEventType, proposal.Id.ToString(), now);
        var saved = await repository.SavePendingProposalAsync(proposal, audit, cancellationToken);
        return saved is null ? new(ProposalOutcome.Conflict) : new(ProposalOutcome.Saved, saved);
    }

    private static bool IsValid(RepairSuggestion suggestion, RepairReport report)
    {
        if (!HasText(suggestion.Diagnosis) || !HasText(suggestion.Proposal) ||
            !HasText(suggestion.Scope) || !HasText(suggestion.Risk) || !HasText(suggestion.Evidence))
        {
            return false;
        }

        var quote = suggestion.Evidence.Trim();
        return quote.Length >= MinimumEvidenceLength
            && (report.Description.Contains(quote, StringComparison.Ordinal)
                || report.Title?.Contains(quote, StringComparison.Ordinal) == true
                || report.AffectedFunctionality?.Contains(quote, StringComparison.Ordinal) == true);
    }

    private static bool HasText(string? value) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 2000;
}
