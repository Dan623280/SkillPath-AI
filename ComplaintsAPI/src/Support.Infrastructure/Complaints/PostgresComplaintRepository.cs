using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using Microsoft.EntityFrameworkCore;

namespace ComplaintsAPI.Infrastructure.Complaints;

public sealed class PostgresComplaintRepository(ComplaintsDbContext dbContext) : IComplaintRepository
{
    public async Task AddAsync(Complaint complaint, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        dbContext.Complaints.Add(complaint);
        dbContext.Set<AuditEvent>().Add(auditEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<Complaint?> FindAsync(Guid id, Guid? reporterUserId, CancellationToken cancellationToken) =>
        dbContext.Complaints.AsNoTracking().SingleOrDefaultAsync(
            complaint => complaint.Id == id && (reporterUserId == null || complaint.ReporterUserId == reporterUserId),
            cancellationToken);

    public async Task<IReadOnlyList<Complaint>> ListAsync(
        Guid? reporterUserId, int offset, int limit, ComplaintFilter? filter, CancellationToken cancellationToken)
    {
        var query = dbContext.Complaints.AsNoTracking();
        if (reporterUserId is { } authorId) query = query.Where(item => item.ReporterUserId == authorId);
        if (filter?.Status is { } status) query = query.Where(item => item.Status == status);
        if (filter?.Kind is { } kind) query = query.Where(item => item.Kind == kind);
        if (filter?.Priority is { } priority)
        {
            query = query.Where(item => dbContext.Set<Classification>()
                .Where(entry => entry.ComplaintId == item.Id)
                .OrderByDescending(entry => entry.CreatedAt).ThenByDescending(entry => entry.Id)
                .Select(entry => entry.Priority).FirstOrDefault() == priority);
        }

        return await query.OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditEvent>> ReadHistoryAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.Set<AuditEvent>().AsNoTracking().Where(entry => entry.ComplaintId == id)
            .OrderBy(entry => entry.CreatedAt).ThenBy(entry => entry.Id).ToListAsync(cancellationToken);

    public Task<bool> HasBlockingProposalAsync(Guid complaintId, CancellationToken cancellationToken) =>
        dbContext.Set<RepairProposal>().AnyAsync(item =>
            item.ComplaintId == complaintId && RepairProposal.BlockingStatuses.Contains(item.Status), cancellationToken);

    public async Task<RepairProposal?> SavePendingProposalAsync(
        RepairProposal proposal, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        if (!await LockComplaintInAttentionAsync(proposal.ComplaintId, cancellationToken) ||
            await HasBlockingProposalAsync(proposal.ComplaintId, cancellationToken))
        {
            return null;
        }

        var version = await dbContext.Set<RepairProposal>()
            .Where(item => item.ComplaintId == proposal.ComplaintId)
            .MaxAsync(item => (int?)item.Version, cancellationToken) ?? 0;
        var saved = proposal with { Version = version + 1, CreatedAt = DateTimeOffset.UtcNow };
        dbContext.Set<RepairProposal>().Add(saved);
        dbContext.Set<AuditEvent>().Add(auditEvent with { CreatedAt = saved.CreatedAt });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return saved;
    }

    public async Task<IReadOnlyList<RepairProposalReview>> ListProposalsAsync(Guid complaintId, CancellationToken cancellationToken) =>
        await (from proposal in dbContext.Set<RepairProposal>().AsNoTracking()
               where proposal.ComplaintId == complaintId
               join decision in dbContext.Set<RepairApproval>().AsNoTracking()
                   on proposal.Id equals decision.RepairProposalId into approvals
               from approval in approvals.DefaultIfEmpty()
               orderby proposal.Version descending
               select new RepairProposalReview(proposal, approval)).ToListAsync(cancellationToken);

    public async Task<RepairDecisionResult> SaveProposalDecisionAsync(
        Guid complaintId, RepairApproval decision, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var locked = await LockComplaintInAttentionAsync(complaintId, cancellationToken);
        var proposal = await dbContext.Set<RepairProposal>().AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == decision.RepairProposalId && item.ComplaintId == complaintId, cancellationToken);
        if (proposal is null) return new(RepairDecisionOutcome.NotFound);
        if (!locked || proposal.Status != RepairProposal.Pending) return new(RepairDecisionOutcome.Conflict);

        var updated = await dbContext.Set<RepairProposal>()
            .Where(item => item.Id == proposal.Id && item.Status == RepairProposal.Pending)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, decision.Decision), cancellationToken);
        if (updated == 0) return new(RepairDecisionOutcome.Conflict);

        var saved = decision with { CreatedAt = DateTimeOffset.UtcNow };
        dbContext.Set<RepairApproval>().Add(saved);
        dbContext.Set<AuditEvent>().Add(auditEvent with { CreatedAt = saved.CreatedAt });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(RepairDecisionOutcome.Saved, new(proposal with { Status = saved.Decision }, saved));
    }

    private async Task<bool> LockComplaintInAttentionAsync(Guid complaintId, CancellationToken cancellationToken)
    {
        // Serializa generaciones, decisiones y cambios de estado de la misma incidencia.
        var locked = await dbContext.Database.SqlQuery<Guid>($"""
            SELECT id FROM support.complaints
            WHERE id = {complaintId} AND status = {ComplaintStatuses.InProgress}
            FOR UPDATE
            """).ToListAsync(cancellationToken);
        return locked.Count > 0;
    }

    public async Task<bool> SaveStatusChangeAsync(
        string expectedStatus, string status, AuditEvent auditEvent, CancellationToken cancellationToken) =>
        await SaveWorkflowChangeAsync(null, expectedStatus, status, auditEvent, cancellationToken) is not null;

    public Task<ClassificationSaveResult?> SaveClassificationAsync(
        Classification? classification, string expectedStatus, AuditEvent auditEvent, CancellationToken cancellationToken) =>
        SaveWorkflowChangeAsync(classification, expectedStatus, ComplaintStatuses.AfterClassification(classification),
            auditEvent, cancellationToken);

    private async Task<ClassificationSaveResult?> SaveWorkflowChangeAsync(
        Classification? classification, string expectedStatus, string status, AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var updated = await dbContext.Complaints
            .Where(item => item.Id == auditEvent.ComplaintId && item.Status == expectedStatus)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.Status, status), cancellationToken);

        if (updated == 0) return null;

        // El bloqueo de la fila establece el orden de los eventos para esta incidencia.
        var now = DateTimeOffset.UtcNow;
        if (status == ComplaintStatuses.Resolved)
        {
            var closed = await dbContext.Set<RepairProposal>()
                .Where(item => item.ComplaintId == auditEvent.ComplaintId && item.Status == RepairProposal.Pending)
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.Status, RepairProposal.ClosedWithoutDecision), cancellationToken);
            if (closed > 0)
            {
                dbContext.Set<AuditEvent>().Add(new AuditEvent(Guid.NewGuid(), auditEvent.ComplaintId,
                    auditEvent.ActorUserId, RepairProposal.ClosedAuditEventType, null, now));
            }
        }

        var saved = classification is null ? null : classification with { CreatedAt = now };
        if (saved is not null) dbContext.Set<Classification>().Add(saved);
        dbContext.Set<AuditEvent>().Add(auditEvent with { CreatedAt = now });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ClassificationSaveResult(status, saved);
    }
}
