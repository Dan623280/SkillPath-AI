using Billing.Application.DTOs.Subscriptions;
using Billing.Application.Interfaces;
using Billing.Application.Interfaces.Payments;
using Billing.Application.Interfaces.Repositories;
using Billing.Domain.Entities;
using Billing.Domain.Enums;

namespace Billing.Application.UseCases.Subscriptions;

public class ActivateSubscriptionUseCase
{
    private readonly IPlanRepository _planRepository;
    private readonly ISubscriptionRepository _subscriptionRepository;
    private readonly IPaymentAttemptRepository _paymentAttemptRepository;
    private readonly IPaymentSimulator _paymentSimulator;
    private readonly IUnitOfWork _unitOfWork;

    public ActivateSubscriptionUseCase(
        IPlanRepository planRepository,
        ISubscriptionRepository subscriptionRepository,
        IPaymentAttemptRepository paymentAttemptRepository,
        IPaymentSimulator paymentSimulator,
        IUnitOfWork unitOfWork)
    {
        _planRepository = planRepository;
        _subscriptionRepository = subscriptionRepository;
        _paymentAttemptRepository = paymentAttemptRepository;
        _paymentSimulator = paymentSimulator;
        _unitOfWork = unitOfWork;
    }

    public async Task<SubscriptionResponseDto> ExecuteAsync(
        Guid userId,
        ActivateSubscriptionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("El usuario no es válido.");

        if (request is null)
            throw new ArgumentNullException(nameof(request));

        var plan = await _planRepository.GetByIdAsync(request.PlanId);

        if (plan is null)
            throw new KeyNotFoundException("El plan solicitado no existe.");

        if (!plan.IsActive)
            throw new InvalidOperationException("El plan no está disponible.");

        if (plan.Type != PlanType.Premium)
            throw new InvalidOperationException(
                "Solo se pueden activar suscripciones Premium mediante pago.");

        if (plan.DurationInDays <= 0)
            throw new InvalidOperationException(
                "El plan Premium debe tener una duración válida.");

        var currentSubscription =
            await _subscriptionRepository.GetCurrentByUserIdAsync(userId);

        if (currentSubscription is not null &&
            currentSubscription.HasPremiumAccess())
        {
            throw new InvalidOperationException(
                "El usuario ya tiene acceso Premium.");
        }

        var paymentAttempt = new PaymentAttempt(
            userId,
            plan.Id,
            plan.Price);

        bool paymentSucceeded = await _paymentSimulator.ProcessPaymentAsync(
            plan.Price,
            cancellationToken);

        if (!paymentSucceeded)
        {
            paymentAttempt.MarkAsFailed("El pago simulado fue rechazado.");

            await _paymentAttemptRepository.AddAsync(paymentAttempt);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            throw new InvalidOperationException(
                "No fue posible activar Premium porque el pago fue rechazado.");
        }

        paymentAttempt.MarkAsSuccessful();

        DateTime startDate = DateTime.UtcNow;
        DateTime endDate = startDate.AddDays(plan.DurationInDays);

        var subscription = new Subscription(
            userId,
            plan.Id,
            startDate,
            endDate);

        await _paymentAttemptRepository.AddAsync(paymentAttempt);
        await _subscriptionRepository.AddAsync(subscription);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new SubscriptionResponseDto
        {
            Id = subscription.Id,
            PlanId = plan.Id,
            PlanName = plan.Name,
            Status = subscription.Status,
            StartDate = subscription.StartDate,
            EndDate = subscription.EndDate,
            CancelledAt = subscription.CancelledAt,
            HasPremiumAccess = subscription.HasPremiumAccess()
        };
    }
}