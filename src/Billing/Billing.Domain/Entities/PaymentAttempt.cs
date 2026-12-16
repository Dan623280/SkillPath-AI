using Billing.Domain.Enums;
using Billing.Domain.Exceptions;
using Billing.Domain.Shared;

namespace Billing.Domain.Entities;

public class PaymentAttempt : BaseEntity
{
    public Guid UserId { get; private set; }

    public Guid PlanId { get; private set; }

    public decimal Amount { get; private set; }

    public PaymentStatus Status { get; private set; }

    public DateTime? ProcessedAt { get; private set; }

    public string? FailureReason { get; private set; }

    public PaymentAttempt(
        Guid userId,
        Guid planId,
        decimal amount)
    {
        if (userId == Guid.Empty)
            throw new DomainException("El usuario es obligatorio.");

        if (planId == Guid.Empty)
            throw new DomainException("El plan es obligatorio.");

        if (amount <= 0)
            throw new DomainException("El valor del pago debe ser mayor que cero.");

        UserId = userId;
        PlanId = planId;
        Amount = amount;
        Status = PaymentStatus.Pending;
    }

    public void MarkAsSuccessful()
    {
        EnsurePending();

        Status = PaymentStatus.Succeeded;
        ProcessedAt = DateTime.UtcNow;
    }

    public void MarkAsFailed(string reason)
    {
        EnsurePending();

        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Debe indicar el motivo del fallo.");

        if (reason.Length > 500)
            throw new DomainException("El motivo del fallo no puede superar los 500 caracteres.");

        Status = PaymentStatus.Failed;
        FailureReason = reason;
        ProcessedAt = DateTime.UtcNow;
    }

    private void EnsurePending()
    {
        if (Status != PaymentStatus.Pending)
            throw new DomainException("El intento de pago ya fue procesado.");
    }
}