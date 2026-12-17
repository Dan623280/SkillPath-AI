using Billing.Application.Interfaces.Payments;

namespace Billing.Infrastructure.Payments;

public class PaymentSimulator : IPaymentSimulator
{
    public Task<bool> ProcessPaymentAsync(
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (amount <= 0)
            return Task.FromResult(false);

        // Simulación: 80 % de probabilidad de éxito.
        bool paymentSucceeded = Random.Shared.Next(1, 101) <= 80;

        return Task.FromResult(paymentSucceeded);
    }
}