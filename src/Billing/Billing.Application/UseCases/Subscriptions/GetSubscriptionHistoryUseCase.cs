using Billing.Application.DTOs.Subscriptions;
using Billing.Application.Interfaces.Repositories;

namespace Billing.Application.UseCases.Subscriptions;

public class GetSubscriptionHistoryUseCase
{
    private readonly ISubscriptionRepository _subscriptionRepository;
    private readonly IPlanRepository _planRepository;

    public GetSubscriptionHistoryUseCase(
        ISubscriptionRepository subscriptionRepository,
        IPlanRepository planRepository)
    {
        _subscriptionRepository = subscriptionRepository;
        _planRepository = planRepository;
    }

    public async Task<IEnumerable<SubscriptionResponseDto>> ExecuteAsync(
        Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("El usuario no es válido.");

        var subscriptions =
            await _subscriptionRepository.GetHistoryByUserIdAsync(userId);

        var result = new List<SubscriptionResponseDto>();

        foreach (var subscription in subscriptions)
        {
            var plan = await _planRepository.GetByIdAsync(subscription.PlanId);

            if (plan is null)
                throw new KeyNotFoundException(
                    $"No se encontró el plan asociado a la suscripción {subscription.Id}.");

            result.Add(new SubscriptionResponseDto
            {
                Id = subscription.Id,
                PlanId = subscription.PlanId,
                PlanName = plan.Name,
                Status = subscription.Status,
                StartDate = subscription.StartDate,
                EndDate = subscription.EndDate,
                CancelledAt = subscription.CancelledAt,
                HasPremiumAccess = subscription.HasPremiumAccess()
            });
        }

        return result;
    }
}