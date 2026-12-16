using Billing.Domain.Entities;

namespace Billing.Application.Interfaces.Repositories;

public interface IPlanRepository
{
    Task<Plan?> GetByIdAsync(Guid id);

    Task<Plan?> GetByTypeAsync(
        Billing.Domain.Enums.PlanType type);

    Task<IEnumerable<Plan>> GetAllAsync();

    Task<IEnumerable<Plan>> GetActiveAsync();

    Task AddAsync(Plan plan);

    Task UpdateAsync(Plan plan);
}