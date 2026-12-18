using Billing.Application.DTOs.Subscriptions;
using Billing.Application.Interfaces.Repositories;
using Billing.Domain.Enums;

namespace Billing.Application.UseCases.Subscriptions;

public class GetSubscriptionAccessUseCase
{
    private readonly ISubscriptionRepository _subscriptionRepository;
    private readonly IPlanRepository _planRepository;

    public GetSubscriptionAccessUseCase(
        ISubscriptionRepository subscriptionRepository,
        IPlanRepository planRepository)
    {
        _subscriptionRepository = subscriptionRepository;
        _planRepository = planRepository;
    }

    public async Task<SubscriptionAccessResponseDto> ExecuteAsync(
        Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("El usuario no es válido.");

        var response = new SubscriptionAccessResponseDto
        {
            UserId = userId,
            Plan = "Free",
            HasPremium = false
        };

        var subscription =
            await _subscriptionRepository.GetCurrentByUserIdAsync(userId);

        if (subscription is null)
            return response;

        if (!subscription.HasPremiumAccess())
            return response;

        var plan = await _planRepository.GetByIdAsync(subscription.PlanId);

        if (plan is null)
            throw new KeyNotFoundException(
                "No se encontró el plan asociado a la suscripción.");

        if (plan.Type != PlanType.Premium || !plan.IsActive)
            return response;

        response.Plan = plan.Name;
        response.HasPremium = true;

        return response;
    }
}