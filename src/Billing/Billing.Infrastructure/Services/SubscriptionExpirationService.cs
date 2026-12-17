using Billing.Application.Interfaces;
using Billing.Application.Interfaces.Repositories;

namespace Billing.Infrastructure.Services;

public class SubscriptionExpirationService
{
    private readonly ISubscriptionRepository _subscriptionRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SubscriptionExpirationService(
        ISubscriptionRepository subscriptionRepository,
        IUnitOfWork unitOfWork)
    {
        _subscriptionRepository = subscriptionRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<int> ExpireSubscriptionsAsync(
        CancellationToken cancellationToken = default)
    {
        DateTime utcNow = DateTime.UtcNow;

        var expiredSubscriptions =
            await _subscriptionRepository.GetExpiredSubscriptionsAsync(utcNow);

        int expiredCount = 0;

        foreach (var subscription in expiredSubscriptions)
        {
            subscription.Expire(utcNow);

            await _subscriptionRepository.UpdateAsync(subscription);

            expiredCount++;
        }

        if (expiredCount > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return expiredCount;
    }
}