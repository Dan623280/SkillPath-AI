using Billing.Application.DTOs.Subscriptions;
using Billing.Application.Interfaces;
using Billing.Application.Interfaces.Repositories;
using Billing.Domain.Enums;
using Billing.Domain.Exceptions;

namespace Billing.Application.UseCases.Subscriptions;

public class CancelSubscriptionUseCase
{
    private readonly ISubscriptionRepository _subscriptionRepository;
    private readonly IPlanRepository _planRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CancelSubscriptionUseCase(
        ISubscriptionRepository subscriptionRepository,
        IPlanRepository planRepository,
        IUnitOfWork unitOfWork)
    {
        _subscriptionRepository = subscriptionRepository;
        _planRepository = planRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<SubscriptionResponseDto> ExecuteAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("El usuario no es válido.");

        var subscription =
            await _subscriptionRepository.GetCurrentByUserIdAsync(userId);

        if (subscription is null)
            throw new KeyNotFoundException(
                "El usuario no tiene una suscripción vigente.");

        if (subscription.Status != SubscriptionStatus.Active)
            throw new DomainException(
                "La suscripción no se encuentra activa.");

        var plan = await _planRepository.GetByIdAsync(subscription.PlanId);

        if (plan is null)
            throw new KeyNotFoundException(
                "No se encontró el plan asociado a la suscripción.");

        subscription.Cancel();

        await _subscriptionRepository.UpdateAsync(subscription);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new SubscriptionResponseDto
        {
            Id = subscription.Id,
            PlanId = subscription.PlanId,
            PlanName = plan.Name,
            Status = subscription.Status,
            StartDate = subscription.StartDate,
            EndDate = subscription.EndDate,
            CancelledAt = subscription.CancelledAt,
            HasPremiumAccess = subscription.HasPremiumAccess()
        };
    }
}