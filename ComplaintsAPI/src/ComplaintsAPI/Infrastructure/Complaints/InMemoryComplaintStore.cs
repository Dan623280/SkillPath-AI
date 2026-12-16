using System.Collections.Concurrent;
using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Infrastructure.Complaints;

public sealed class InMemoryComplaintStore : IComplaintRepository
{
    private readonly ConcurrentDictionary<Guid, Complaint> complaints = new();

    public Task AddAsync(Complaint complaint, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!complaints.TryAdd(complaint.Id, complaint))
        {
            throw new InvalidOperationException("El identificador de la incidencia ya existe.");
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Complaint>> ListAsync(
        Guid? reporterUserId, int offset, int limit, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<Complaint> results = complaints.Values
            .Where(complaint => reporterUserId is null || complaint.ReporterUserId == reporterUserId)
            .OrderByDescending(complaint => complaint.CreatedAt)
            .ThenByDescending(complaint => complaint.Id)
            .Skip(offset)
            .Take(limit)
            .ToArray();

        return Task.FromResult(results);
    }
}
