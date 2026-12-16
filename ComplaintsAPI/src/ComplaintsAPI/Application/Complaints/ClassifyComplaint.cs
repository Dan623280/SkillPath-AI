using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public enum ClassificationOutcome { Saved, InvalidInput, NotFound, StateConflict }

public sealed record ClassificationResult(ClassificationOutcome Outcome, Classification? Classification = null);

public sealed class ClassifyComplaint(IComplaintRepository repository)
{
    private static readonly string[] Modules = ["Identity", "Billing", "Learning", "Assessment", "Tutors", "Support", "Otro"];

    public static bool IsPriority(string? value) => value is "Baja" or "Media" or "Alta";

    public async Task<ClassificationResult> ExecuteAsync(Guid id, Guid actorId, string module, string priority,
        CancellationToken cancellationToken)
    {
        if (!Modules.Contains(module) || !IsPriority(priority))
        {
            return new(ClassificationOutcome.InvalidInput);
        }

        var complaint = await repository.FindAsync(id, null, cancellationToken);
        if (complaint is null)
        {
            return new(ClassificationOutcome.NotFound);
        }

        if (!ComplaintStatuses.CanClassify(complaint.Status))
        {
            return new(ClassificationOutcome.StateConflict);
        }

        var now = DateTimeOffset.UtcNow;
        var classification = new Classification(Guid.NewGuid(), id, module, complaint.Kind, priority, null, actorId, now);
        var eventType = complaint.Status == ComplaintStatuses.Received
            ? ComplaintStatuses.Classified : "Clasificación actualizada";
        var audit = new AuditEvent(Guid.NewGuid(), id, actorId, eventType,
            $"Módulo: {module}. Prioridad: {priority}.", now);

        var saved = await repository.SaveClassificationAsync(classification, complaint.Status, audit, cancellationToken);
        return saved is null ? new(ClassificationOutcome.StateConflict) : new(ClassificationOutcome.Saved, saved);
    }
}
