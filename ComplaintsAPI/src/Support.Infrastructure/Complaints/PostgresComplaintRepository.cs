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
        var saved = classification is null ? null : classification with { CreatedAt = now };
        if (saved is not null) dbContext.Set<Classification>().Add(saved);
        dbContext.Set<AuditEvent>().Add(auditEvent with { CreatedAt = now });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ClassificationSaveResult(status, saved);
    }
}
