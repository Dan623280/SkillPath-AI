using Billing.Application.DTOs.Subscriptions;
using Billing.Application.Interfaces.Repositories;
using Billing.Domain.Enums;

namespace Billing.Application.UseCases.Administration;

public class GetSubscriptionsByStatusUseCase
{
    private readonly ISubscriptionRepository _subscriptionRepository;
    private readonly IPlanRepository _planRepository;

    public GetSubscriptionsByStatusUseCase(
        ISubscriptionRepository subscriptionRepository,
        IPlanRepository planRepository)
    {
        _subscriptionRepository = subscriptionRepository;
        _planRepository = planRepository;
    }

    public async Task<IEnumerable<SubscriptionResponseDto>> ExecuteAsync(
        SubscriptionStatus status)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentException("El estado de suscripción no es válido.");

        var subscriptions =
            await _subscriptionRepository.GetByStatusAsync(status);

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