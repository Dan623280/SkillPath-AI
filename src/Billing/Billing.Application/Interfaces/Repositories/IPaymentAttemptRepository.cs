using Billing.Domain.Entities;
using Billing.Domain.Enums;

namespace Billing.Application.Interfaces.Repositories;

public interface IPaymentAttemptRepository
{
    Task<PaymentAttempt?> GetByIdAsync(Guid id);

    Task<IEnumerable<PaymentAttempt>> GetByUserIdAsync(Guid userId);

    Task<IEnumerable<PaymentAttempt>> GetByStatusAsync(
        PaymentStatus status);

    Task<IEnumerable<PaymentAttempt>> GetAllAsync();

    Task AddAsync(PaymentAttempt paymentAttempt);

    Task UpdateAsync(PaymentAttempt paymentAttempt);
}