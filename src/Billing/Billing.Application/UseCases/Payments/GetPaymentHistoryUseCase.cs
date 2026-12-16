using Billing.Application.DTOs.Payments;
using Billing.Application.Interfaces.Repositories;

namespace Billing.Application.UseCases.Payments;

public class GetPaymentHistoryUseCase
{
    private readonly IPaymentAttemptRepository _paymentAttemptRepository;

    public GetPaymentHistoryUseCase(
        IPaymentAttemptRepository paymentAttemptRepository)
    {
        _paymentAttemptRepository = paymentAttemptRepository;
    }

    public async Task<IEnumerable<PaymentAttemptResponseDto>> ExecuteAsync(
        Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("El usuario no es válido.");

        var payments =
            await _paymentAttemptRepository.GetByUserIdAsync(userId);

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