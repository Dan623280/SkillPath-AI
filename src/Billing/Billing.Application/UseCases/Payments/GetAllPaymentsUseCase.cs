using Billing.Application.DTOs.Payments;
using Billing.Application.Interfaces.Repositories;

namespace Billing.Application.UseCases.Payments;

public class GetAllPaymentsUseCase
{
    private readonly IPaymentAttemptRepository _paymentAttemptRepository;

    public GetAllPaymentsUseCase(
        IPaymentAttemptRepository paymentAttemptRepository)
    {
        _paymentAttemptRepository = paymentAttemptRepository;
    }

    public async Task<IEnumerable<PaymentAttemptResponseDto>> ExecuteAsync()
    {
        var payments = await _paymentAttemptRepository.GetAllAsync();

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