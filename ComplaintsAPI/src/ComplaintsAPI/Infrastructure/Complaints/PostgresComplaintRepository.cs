using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using Microsoft.EntityFrameworkCore;

namespace ComplaintsAPI.Infrastructure.Complaints;

public sealed class PostgresComplaintRepository(ComplaintsDbContext dbContext) : IComplaintRepository
{
    public async Task AddAsync(Complaint complaint, CancellationToken cancellationToken)
    {
        dbContext.Complaints.Add(complaint);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Complaint>> ListAsync(
        Guid? reporterUserId, int offset, int limit, CancellationToken cancellationToken)
    {
        var query = dbContext.Complaints.AsNoTracking();

        if (reporterUserId is { } authorId)
        {
            query = query.Where(complaint => complaint.ReporterUserId == authorId);
        }

        return await query
            .OrderByDescending(complaint => complaint.CreatedAt)
            .ThenByDescending(complaint => complaint.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }
}
