using Billing.Application.Interfaces.Repositories;
using Billing.Domain.Entities;
using Billing.Domain.Enums;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public class PlanRepository : IPlanRepository
{
    private readonly BillingDbContext _context;

    public PlanRepository(BillingDbContext context)
    {
        _context = context;
    }

    public async Task<Plan?> GetByIdAsync(Guid id)
    {
        return await _context.Plans
            .FirstOrDefaultAsync(plan => plan.Id == id);
    }

    public async Task<Plan?> GetByTypeAsync(PlanType type)
    {
        return await _context.Plans
            .FirstOrDefaultAsync(plan => plan.Type == type);
    }

    public async Task<IEnumerable<Plan>> GetAllAsync()
    {
        return await _context.Plans
            .ToListAsync();
    }

    public async Task<IEnumerable<Plan>> GetActiveAsync()
    {
        return await _context.Plans
            .Where(plan => plan.IsActive)
            .ToListAsync();
    }

    public async Task AddAsync(Plan plan)
    {
        await _context.Plans.AddAsync(plan);
    }

    public Task UpdateAsync(Plan plan)
    {
        _context.Plans.Update(plan);

        return Task.CompletedTask;
    }
}