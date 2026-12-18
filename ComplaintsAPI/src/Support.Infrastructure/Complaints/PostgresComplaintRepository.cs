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
               join execution in dbContext.Set<RepairExecution>().AsNoTracking()
                   on (Guid?)approval.Id equals (Guid?)execution.RepairApprovalId into executions
               from executed in executions.DefaultIfEmpty()
               orderby proposal.Version descending
               select new RepairProposalReview(proposal, approval, executed)).ToListAsync(cancellationToken);

    public async Task<RepairDecisionResult> SaveProposalDecisionAsync(
        Guid complaintId, RepairApproval decision, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var complaint = await LockComplaintAsync(complaintId, cancellationToken);
        var proposal = await dbContext.Set<RepairProposal>().AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == decision.RepairProposalId && item.ComplaintId == complaintId, cancellationToken);
        if (proposal is null) return new(RepairDecisionOutcome.NotFound);
        if (complaint?.Status != ComplaintStatuses.InProgress || proposal.Status != RepairProposal.Pending ||
            (decision.Operation is not null && complaint.CourseId != decision.TargetCourseId))
            return new(RepairDecisionOutcome.Conflict);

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

    public async Task<RepairExecutionResult> ExecuteApprovedRepairAsync(
        Guid complaintId, Guid proposalId, Guid administratorId, string? resolutionContext, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var complaint = await LockComplaintAsync(complaintId, cancellationToken);
        if (complaint is null) return new(RepairExecutionOutcome.NotFound);

        var proposal = await dbContext.Set<RepairProposal>().AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == proposalId && item.ComplaintId == complaintId, cancellationToken);
        if (proposal is null) return new(RepairExecutionOutcome.NotFound);

        var approval = await dbContext.Set<RepairApproval>().AsNoTracking().SingleOrDefaultAsync(
            item => item.RepairProposalId == proposalId, cancellationToken);
        if (approval is null || !RepairOperations.IsAuthorized(proposal, approval))
            return new(RepairExecutionOutcome.Conflict);

        var recorded = await dbContext.Set<RepairExecution>().AsNoTracking().SingleOrDefaultAsync(
            item => item.RepairApprovalId == approval.Id, cancellationToken);
        if (recorded is not null) return new(RepairExecutionOutcome.AlreadyRecorded, recorded, complaint.Status, complaint.CourseId);
        if (complaint.Status != ComplaintStatuses.InProgress) return new(RepairExecutionOutcome.Conflict);

        var startedAt = DateTimeOffset.UtcNow;
        var after = await DetachCourseAsync(complaint, approval.TargetCourseId!.Value, cancellationToken);
        var verified = after is not null;
        if (after is null)
        {
            await dbContext.Complaints.Where(item => item.Id == complaint.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, ComplaintStatuses.ManualReview), cancellationToken);
            after = await FindAsync(complaint.Id, null, cancellationToken);
            if (after?.Status != ComplaintStatuses.ManualReview || after.CourseId != complaint.CourseId)
                throw new InvalidOperationException("La derivación a revisión manual no pudo verificarse.");
        }

        var now = DateTimeOffset.UtcNow;
        var verification = verified ? RepairOperations.VerifiedResolution
            : "La asociación autorizada cambió o no se pudo verificar la reparación. Se requiere revisión manual.";
        var execution = new RepairExecution(Guid.NewGuid(), approval.Id,
            verified ? RepairOperations.Verified : RepairOperations.ManualReview,
            RepairOperations.Snapshot(complaint), RepairOperations.Snapshot(after), verification, startedAt, now,
            approval.Operation, administratorId);
        dbContext.Set<RepairExecution>().Add(execution);
        dbContext.Set<AuditEvent>().Add(ExecuteRepair.BuildAudit(complaint.Id, administratorId, execution, now));
        dbContext.Set<AuditEvent>().Add(new AuditEvent(Guid.NewGuid(), complaint.Id, administratorId,
            after.Status, verified ? RepairOperations.DescribeResolution(resolutionContext) : null, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(RepairExecutionOutcome.Saved, execution, after.Status, after.CourseId);
    }

    private async Task<Complaint?> DetachCourseAsync(Complaint complaint, Guid authorizedCourseId, CancellationToken cancellationToken)
    {
        if (complaint.CourseId != authorizedCourseId) return null;

        const string savepoint = "before_detach_course";
        var transaction = dbContext.Database.CurrentTransaction!;
        await transaction.CreateSavepointAsync(savepoint, cancellationToken);
        var updated = await dbContext.Complaints
            .Where(item => item.Id == complaint.Id && item.Status == ComplaintStatuses.InProgress && item.CourseId == authorizedCourseId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.CourseId, (Guid?)null)
                .SetProperty(item => item.Status, ComplaintStatuses.Resolved), cancellationToken);
        var result = await FindAsync(complaint.Id, null, cancellationToken);
        if (updated == 1 && result is { CourseId: null, Status: ComplaintStatuses.Resolved })
        {
            return result;
        }

        await transaction.RollbackToSavepointAsync(savepoint, cancellationToken);
        return null;
    }

    private async Task<bool> LockComplaintInAttentionAsync(Guid complaintId, CancellationToken cancellationToken) =>
        (await LockComplaintAsync(complaintId, cancellationToken))?.Status == ComplaintStatuses.InProgress;

    private async Task<Complaint?> LockComplaintAsync(Guid complaintId, CancellationToken cancellationToken)
    {
        // Serializa las mutaciones de la incidencia y sus propuestas.
        var locked = await dbContext.Complaints.FromSqlInterpolated($"""
            SELECT * FROM support.complaints WHERE id = {complaintId} FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        return locked.SingleOrDefault();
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
