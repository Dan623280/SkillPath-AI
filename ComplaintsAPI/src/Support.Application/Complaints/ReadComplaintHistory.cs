using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public sealed record ComplaintHistoryEntry(string EventType, DateTimeOffset CreatedAt, string? Details, Guid? ActorUserId);

public sealed class ReadComplaintHistory(IComplaintRepository repository)
{
    public async Task<IReadOnlyList<ComplaintHistoryEntry>?> ExecuteAsync(Guid id, Guid? reporterUserId,
        CancellationToken cancellationToken)
    {
        var complaint = await repository.FindAsync(id, reporterUserId, cancellationToken);
        if (complaint is null)
        {
            return null;
        }

        var history = await repository.ReadHistoryAsync(id, cancellationToken);
        var entries = new List<ComplaintHistoryEntry>();
        var isAdmin = reporterUserId is null;

        // Las incidencias anteriores a la auditoría ya tienen su fecha de recepción registrada.
        if (!history.Any(entry => entry.EventType == ComplaintStatuses.Received))
        {
            entries.Add(new(ComplaintStatuses.Received, complaint.CreatedAt, null,
                isAdmin ? complaint.ReporterUserId : null));
        }

        entries.AddRange(history
            .Where(entry => isAdmin || entry.EventType is ComplaintStatuses.Received or ComplaintStatuses.Classified or ComplaintStatuses.ManualReview)
            .Select(entry => new ComplaintHistoryEntry(entry.EventType, entry.CreatedAt,
                isAdmin ? entry.Details : null, isAdmin ? entry.ActorUserId : null)));

        return entries;
    }
}
