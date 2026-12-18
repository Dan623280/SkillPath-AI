using Billing.Application.DTOs.Payments;
using Billing.Application.Interfaces.Repositories;
using Billing.Domain.Enums;

namespace Billing.Application.UseCases.Payments;

public class GetPaymentsByStatusUseCase
{
    private readonly IPaymentAttemptRepository _paymentAttemptRepository;

    public GetPaymentsByStatusUseCase(
        IPaymentAttemptRepository paymentAttemptRepository)
    {
        _paymentAttemptRepository = paymentAttemptRepository;
    }

    public async Task<IEnumerable<PaymentAttemptResponseDto>> ExecuteAsync(
        PaymentStatus status)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentException("El estado del pago no es válido.");

        var payments =
            await _paymentAttemptRepository.GetByStatusAsync(status);

        return payments.Select(payment => new PaymentAttemptResponseDto
        {
            Id = payment.Id,
            UserId = payment.UserId,
            PlanId = payment.PlanId,
            Amount = payment.Amount,
            Status = payment.Status,
            ProcessedAt = payment.ProcessedAt,
            FailureReason = payment.FailureReason
        });
    }
}