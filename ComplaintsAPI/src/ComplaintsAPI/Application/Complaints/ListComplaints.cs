using ComplaintsAPI.Domain.Complaints;

namespace ComplaintsAPI.Application.Complaints;

public sealed class ListComplaints(IComplaintRepository repository)
{
    public Task<IReadOnlyList<Complaint>> ForReporterAsync(
        Guid reporterUserId, int offset, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(reporterUserId, Guid.Empty);
        return repository.ListAsync(reporterUserId, offset, limit, cancellationToken);
    }

    public Task<IReadOnlyList<Complaint>> ForAdministrationAsync(
        int offset, int limit, CancellationToken cancellationToken)
    {
        return repository.ListAsync(null, offset, limit, cancellationToken);
    }
}
