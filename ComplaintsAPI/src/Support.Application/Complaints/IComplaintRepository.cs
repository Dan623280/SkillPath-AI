using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public sealed record ComplaintFilter(string? Status = null, string? Kind = null, string? Priority = null);

public interface IComplaintRepository
{
    Task AddAsync(Complaint complaint, AuditEvent auditEvent, CancellationToken cancellationToken);
    Task<Complaint?> FindAsync(Guid id, Guid? reporterUserId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Complaint>> ListAsync(
        Guid? reporterUserId, int offset, int limit, ComplaintFilter? filter, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditEvent>> ReadHistoryAsync(Guid id, CancellationToken cancellationToken);
    Task<Classification?> SaveClassificationAsync(
        Classification classification, string expectedStatus, AuditEvent auditEvent, CancellationToken cancellationToken);
}
