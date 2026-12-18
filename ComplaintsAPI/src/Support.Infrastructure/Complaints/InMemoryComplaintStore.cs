using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Infrastructure.Complaints;

public sealed class InMemoryComplaintStore : IComplaintRepository
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, Complaint> complaints = new();
    private readonly List<Classification> classifications = [];
    private readonly List<AuditEvent> history = [];
    private readonly List<RepairProposal> proposals = [];
    private readonly Dictionary<Guid, RepairApproval> decisions = [];

    public Task AddAsync(Complaint complaint, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            complaints.Add(complaint.Id, complaint);
            history.Add(auditEvent);
        }
        return Task.CompletedTask;
    }

    public Task<Complaint?> FindAsync(Guid id, Guid? reporterUserId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            complaints.TryGetValue(id, out var complaint);
            return Task.FromResult(reporterUserId is null || complaint?.ReporterUserId == reporterUserId ? complaint : null);
        }
    }

    public Task<IReadOnlyList<Complaint>> ListAsync(
        Guid? reporterUserId, int offset, int limit, ComplaintFilter? filter, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            IReadOnlyList<Complaint> results = complaints.Values
                .Where(item => reporterUserId is null || item.ReporterUserId == reporterUserId)
                .Where(item => filter?.Status is null || item.Status == filter.Status)
                .Where(item => filter?.Kind is null || item.Kind == filter.Kind)
                .Where(item => filter?.Priority is null || classifications
                    .Where(entry => entry.ComplaintId == item.Id)
                    .OrderByDescending(entry => entry.CreatedAt).ThenByDescending(entry => entry.Id)
                    .FirstOrDefault()?.Priority == filter.Priority)
                .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
                .Skip(offset).Take(limit).ToArray();
            return Task.FromResult(results);
        }
    }

    public Task<IReadOnlyList<AuditEvent>> ReadHistoryAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            IReadOnlyList<AuditEvent> result = history.Where(entry => entry.ComplaintId == id)
                .OrderBy(entry => entry.CreatedAt).ThenBy(entry => entry.Id).ToArray();
            return Task.FromResult(result);
        }
    }

    public Task<bool> HasBlockingProposalAsync(Guid complaintId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            return Task.FromResult(proposals.Any(item => item.ComplaintId == complaintId && RepairProposal.BlockingStatuses.Contains(item.Status)));
        }
    }

    public Task<RepairProposal?> SavePendingProposalAsync(
        RepairProposal proposal, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!complaints.TryGetValue(proposal.ComplaintId, out var complaint) ||
                complaint.Status != ComplaintStatuses.InProgress ||
                proposals.Any(item => item.ComplaintId == complaint.Id && RepairProposal.BlockingStatuses.Contains(item.Status)))
            {
                return Task.FromResult<RepairProposal?>(null);
            }

            var version = proposals.Where(item => item.ComplaintId == complaint.Id)
                .Select(item => item.Version).DefaultIfEmpty().Max() + 1;
            var saved = proposal with { Version = version, CreatedAt = DateTimeOffset.UtcNow };
            proposals.Add(saved);
            history.Add(auditEvent with { CreatedAt = saved.CreatedAt });
            return Task.FromResult<RepairProposal?>(saved);
        }
    }

    public Task<IReadOnlyList<RepairProposalReview>> ListProposalsAsync(Guid complaintId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            IReadOnlyList<RepairProposalReview> items = proposals.Where(item => item.ComplaintId == complaintId)
                .OrderByDescending(item => item.Version)
                .Select(item => new RepairProposalReview(item, decisions.GetValueOrDefault(item.Id))).ToArray();
            return Task.FromResult(items);
        }
    }

    public Task<RepairDecisionResult> SaveProposalDecisionAsync(
        Guid complaintId, RepairApproval decision, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var index = proposals.FindIndex(item => item.Id == decision.RepairProposalId && item.ComplaintId == complaintId);
            if (index < 0) return Task.FromResult(new RepairDecisionResult(RepairDecisionOutcome.NotFound));

            var proposal = proposals[index];
            if (complaints[complaintId].Status != ComplaintStatuses.InProgress || proposal.Status != RepairProposal.Pending)
                return Task.FromResult(new RepairDecisionResult(RepairDecisionOutcome.Conflict));

            var saved = decision with { CreatedAt = DateTimeOffset.UtcNow };
            var updated = proposal with { Status = saved.Decision };
            proposals[index] = updated;
            decisions.Add(proposal.Id, saved);
            history.Add(auditEvent with { CreatedAt = saved.CreatedAt });
            return Task.FromResult(new RepairDecisionResult(RepairDecisionOutcome.Saved, new(updated, saved)));
        }
    }

    public async Task<bool> SaveStatusChangeAsync(
        string expectedStatus, string status, AuditEvent auditEvent, CancellationToken cancellationToken) =>
        await SaveWorkflowChangeAsync(null, expectedStatus, status, auditEvent, cancellationToken) is not null;

    public Task<ClassificationSaveResult?> SaveClassificationAsync(
        Classification? classification, string expectedStatus, AuditEvent auditEvent, CancellationToken cancellationToken) =>
        SaveWorkflowChangeAsync(classification, expectedStatus, ComplaintStatuses.AfterClassification(classification),
            auditEvent, cancellationToken);

    private Task<ClassificationSaveResult?> SaveWorkflowChangeAsync(
        Classification? classification, string expectedStatus, string status, AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!complaints.TryGetValue(auditEvent.ComplaintId, out var item) || item.Status != expectedStatus)
                return Task.FromResult<ClassificationSaveResult?>(null);

            var now = DateTimeOffset.UtcNow;
            var saved = classification is null ? null : classification with { CreatedAt = now };
            complaints[item.Id] = item with { Status = status };
            if (status == ComplaintStatuses.Resolved)
            {
                var pending = proposals.FindIndex(proposal => proposal.ComplaintId == item.Id && proposal.Status == RepairProposal.Pending);
                if (pending >= 0)
                {
                    proposals[pending] = proposals[pending] with { Status = RepairProposal.ClosedWithoutDecision };
                    history.Add(new AuditEvent(Guid.NewGuid(), item.Id, auditEvent.ActorUserId, RepairProposal.ClosedAuditEventType, null, now));
                }
            }

            if (saved is not null) classifications.Add(saved);
            history.Add(auditEvent with { CreatedAt = now });
            return Task.FromResult<ClassificationSaveResult?>(new(status, saved));
        }
    }
}
