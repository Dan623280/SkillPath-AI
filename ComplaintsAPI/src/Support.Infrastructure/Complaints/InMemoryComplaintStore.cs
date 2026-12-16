using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Infrastructure.Complaints;

public sealed class InMemoryComplaintStore : IComplaintRepository
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, Complaint> complaints = new();
    private readonly List<Classification> classifications = [];
    private readonly List<AuditEvent> history = [];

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

    public Task<Classification?> SaveClassificationAsync(
        Classification classification, string expectedStatus, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!complaints.TryGetValue(classification.ComplaintId, out var item) || item.Status != expectedStatus)
                return Task.FromResult<Classification?>(null);

            var now = DateTimeOffset.UtcNow;
            var saved = classification with { CreatedAt = now };
            complaints[item.Id] = item with { Status = ComplaintStatuses.Classified };
            classifications.Add(saved);
            history.Add(auditEvent with { CreatedAt = now });
            return Task.FromResult<Classification?>(saved);
        }
    }
}
