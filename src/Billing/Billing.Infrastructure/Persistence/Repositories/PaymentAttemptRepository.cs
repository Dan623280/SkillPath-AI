using Billing.Application.Interfaces.Repositories;
using Billing.Domain.Entities;
using Billing.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public class PaymentAttemptRepository : IPaymentAttemptRepository
{
    private readonly BillingDbContext _context;

    public PaymentAttemptRepository(BillingDbContext context)
    {
        _context = context;
    }

    public async Task<PaymentAttempt?> GetByIdAsync(Guid id)
    {
        return await _context.PaymentAttempts
            .FirstOrDefaultAsync(payment => payment.Id == id);
    }

    public async Task<IEnumerable<PaymentAttempt>> GetByUserIdAsync(
        Guid userId)
    {
        return await _context.PaymentAttempts
            .Where(payment => payment.UserId == userId)
            .OrderByDescending(payment => payment.CreatedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<PaymentAttempt>> GetByStatusAsync(
        PaymentStatus status)
    {
        return await _context.PaymentAttempts
            .Where(payment => payment.Status == status)
            .OrderByDescending(payment => payment.CreatedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<PaymentAttempt>> GetAllAsync()
    {
        return await _context.PaymentAttempts
            .OrderByDescending(payment => payment.CreatedAt)
            .ToListAsync();
    }

    public async Task AddAsync(PaymentAttempt paymentAttempt)
    {
        await _context.PaymentAttempts.AddAsync(paymentAttempt);
    }

    public Task UpdateAsync(PaymentAttempt paymentAttempt)
    {
        _context.PaymentAttempts.Update(paymentAttempt);

        return Task.CompletedTask;
    }
}