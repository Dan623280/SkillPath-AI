using Billing.Application.Interfaces.Repositories;
using Billing.Domain.Entities;
using Billing.Domain.Enums;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public class SubscriptionRepository : ISubscriptionRepository
{
    private readonly BillingDbContext _context;

    public SubscriptionRepository(BillingDbContext context)
    {
        _context = context;
    }

    public async Task<Subscription?> GetByIdAsync(Guid id)
    {
        return await _context.Subscriptions
            .FirstOrDefaultAsync(subscription => subscription.Id == id);
    }

    public async Task<Subscription?> GetCurrentByUserIdAsync(Guid userId)
    {
        DateTime currentDate = DateTime.UtcNow;

        return await _context.Subscriptions
            .Where(subscription =>
                subscription.UserId == userId &&
                subscription.StartDate <= currentDate &&
                subscription.EndDate > currentDate &&
                (subscription.Status == SubscriptionStatus.Active ||
                 subscription.Status == SubscriptionStatus.Cancelled))
            .OrderByDescending(subscription => subscription.StartDate)
            .FirstOrDefaultAsync();
    }

    public async Task<IEnumerable<Subscription>> GetHistoryByUserIdAsync(
        Guid userId)
    {
        return await _context.Subscriptions
            .Where(subscription => subscription.UserId == userId)
            .OrderByDescending(subscription => subscription.StartDate)
            .ToListAsync();
    }

    public async Task<IEnumerable<Subscription>> GetAllAsync()
    {
        return await _context.Subscriptions
            .OrderByDescending(subscription => subscription.CreatedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<Subscription>> GetByStatusAsync(
        SubscriptionStatus status)
    {
        return await _context.Subscriptions
            .Where(subscription => subscription.Status == status)
            .ToListAsync();
    }

    // Consultar suscripciones cuya fecha de finalización ya pasó.
    public async Task<IEnumerable<Subscription>> GetExpiredSubscriptionsAsync(
        DateTime utcNow)
    {
        return await _context.Subscriptions
            .Where(subscription =>
                subscription.EndDate <= utcNow &&
                (subscription.Status == SubscriptionStatus.Active ||
                 subscription.Status == SubscriptionStatus.Cancelled))
            .ToListAsync();
    }

    public async Task AddAsync(Subscription subscription)
    {
        await _context.Subscriptions.AddAsync(subscription);
    }

    public Task UpdateAsync(Subscription subscription)
    {
        _context.Subscriptions.Update(subscription);

        return Task.CompletedTask;
    }
}