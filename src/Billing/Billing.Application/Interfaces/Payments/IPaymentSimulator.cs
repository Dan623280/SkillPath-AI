namespace Billing.Application.Interfaces.Payments;

public interface IPaymentSimulator
{
    Task<bool> ProcessPaymentAsync(
        decimal amount,
        CancellationToken cancellationToken = default);
}