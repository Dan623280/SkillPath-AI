using Billing.Domain.Entities;
using Billing.Domain.Enums;

namespace Billing.Application.Interfaces.Repositories;

public interface ISubscriptionRepository
{
    Task<Subscription?> GetByIdAsync(Guid id);

    Task<Subscription?> GetCurrentByUserIdAsync(Guid userId);

    Task<IEnumerable<Subscription>> GetHistoryByUserIdAsync(Guid userId);

    Task<IEnumerable<Subscription>> GetAllAsync();

    Task<IEnumerable<Subscription>> GetByStatusAsync(
        SubscriptionStatus status);

    Task<IEnumerable<Subscription>> GetExpiredSubscriptionsAsync(
        DateTime utcNow);

    Task AddAsync(Subscription subscription);

    Task UpdateAsync(Subscription subscription);
}