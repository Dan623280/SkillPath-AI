using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public enum StatusChangeOutcome { Saved, InvalidStatus, InvalidResolution, NotFound, StateConflict }

public sealed record StatusChangeResult(StatusChangeOutcome Outcome, Complaint? Complaint = null, string? Error = null);

public sealed class ChangeComplaintStatus(IComplaintRepository repository)
{
    public const int MaxResolutionLength = 2000;

    public async Task<StatusChangeResult> ExecuteAsync(Guid id, Guid administratorId, string status,
        string? resolution, CancellationToken cancellationToken)
    {
        if (status is not (ComplaintStatuses.InProgress or ComplaintStatuses.Resolved))
        {
            return new(StatusChangeOutcome.InvalidStatus, Error: "Selecciona En atención o Resuelta.");
        }

        var note = resolution?.Trim();
        if (status == ComplaintStatuses.Resolved && string.IsNullOrEmpty(note))
        {
            return new(StatusChangeOutcome.InvalidResolution, Error: "Describe qué se hizo para resolver la incidencia.");
        }

        if (status == ComplaintStatuses.InProgress && !string.IsNullOrEmpty(note))
        {
            return new(StatusChangeOutcome.InvalidResolution, Error: "La resolución se registra al marcar la incidencia como resuelta.");
        }

        if (note?.Length > MaxResolutionLength)
        {
            return new(StatusChangeOutcome.InvalidResolution, Error: $"La resolución admite hasta {MaxResolutionLength} caracteres.");
        }

        var complaint = await repository.FindAsync(id, null, cancellationToken);
        if (complaint is null)
        {
            return new(StatusChangeOutcome.NotFound);
        }

        if (!ComplaintStatuses.CanTransitionTo(complaint.Status, status))
        {
            return new(StatusChangeOutcome.StateConflict);
        }

        var audit = new AuditEvent(Guid.NewGuid(), id, administratorId, status,
            status == ComplaintStatuses.Resolved ? note : null, DateTimeOffset.UtcNow);
        var saved = await repository.SaveStatusChangeAsync(complaint.Status, status, audit, cancellationToken);

        return saved
            ? new(StatusChangeOutcome.Saved, complaint with { Status = status })
            : new(StatusChangeOutcome.StateConflict);
    }
}
