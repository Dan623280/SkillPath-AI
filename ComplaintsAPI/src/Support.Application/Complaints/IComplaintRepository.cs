using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public sealed record ComplaintFilter(string? Status = null, string? Kind = null, string? Priority = null);

public sealed record ClassificationSaveResult(string Status, Classification? Classification);

public interface IComplaintRepository
{
    Task AddAsync(Complaint complaint, AuditEvent auditEvent, CancellationToken cancellationToken);
    Task<Complaint?> FindAsync(Guid id, Guid? reporterUserId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Complaint>> ListAsync(
        Guid? reporterUserId, int offset, int limit, ComplaintFilter? filter, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditEvent>> ReadHistoryAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> HasBlockingProposalAsync(Guid complaintId, CancellationToken cancellationToken);
    Task<IReadOnlyList<RepairProposalReview>> ListProposalsAsync(Guid complaintId, CancellationToken cancellationToken);
    Task<RepairDecisionResult> SaveProposalDecisionAsync(
        Guid complaintId, RepairApproval decision, AuditEvent auditEvent, CancellationToken cancellationToken);
    Task<RepairProposal?> SavePendingProposalAsync(
        RepairProposal proposal, AuditEvent auditEvent, CancellationToken cancellationToken);
    Task<RepairExecutionResult> ExecuteApprovedRepairAsync(
        Guid complaintId, Guid proposalId, Guid administratorId, string? resolutionContext, CancellationToken cancellationToken);
    Task<bool> SaveStatusChangeAsync(
        string expectedStatus, string status, AuditEvent auditEvent, CancellationToken cancellationToken);
    Task<ClassificationSaveResult?> SaveClassificationAsync(
        Classification? classification, string expectedStatus, AuditEvent auditEvent, CancellationToken cancellationToken);
}
