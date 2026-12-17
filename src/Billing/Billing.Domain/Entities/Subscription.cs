using Billing.Domain.Enums;
using Billing.Domain.Exceptions;
using Billing.Domain.Shared;

namespace Billing.Domain.Entities;

public class Subscription : BaseEntity
{
    public Guid UserId { get; private set; }

    public Guid PlanId { get; private set; }

    public SubscriptionStatus Status { get; private set; }

    public DateTime StartDate { get; private set; }

    public DateTime EndDate { get; private set; }

    public DateTime? CancelledAt { get; private set; }

    public Subscription(
        Guid userId,
        Guid planId,
        DateTime startDate,
        DateTime endDate)
    {
        if (userId == Guid.Empty)
            throw new DomainException("El usuario es obligatorio.");

        if (planId == Guid.Empty)
            throw new DomainException("El plan es obligatorio.");

        if (startDate.Kind != DateTimeKind.Utc ||
            endDate.Kind != DateTimeKind.Utc)
            throw new DomainException("Las fechas deben estar expresadas en UTC.");

        if (endDate <= startDate)
            throw new DomainException("La fecha de finalización debe ser posterior a la fecha de inicio.");

        UserId = userId;
        PlanId = planId;
        StartDate = startDate;
        EndDate = endDate;
        Status = SubscriptionStatus.Active;
    }

    public void Cancel()
    {
        if (Status != SubscriptionStatus.Active)
            throw new DomainException("Solo se pueden cancelar suscripciones activas.");

        Status = SubscriptionStatus.Cancelled;
        CancelledAt = DateTime.UtcNow;
    }

    public void Expire(DateTime utcNow)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
            throw new DomainException("La fecha debe estar expresada en UTC.");

        if (Status == SubscriptionStatus.Expired)
            throw new DomainException("La suscripción ya está vencida.");

        if (utcNow < EndDate)
            throw new DomainException("La suscripción todavía está vigente.");

        Status = SubscriptionStatus.Expired;
    }

    public bool HasPremiumAccess()
    {
        DateTime currentDate = DateTime.UtcNow;

        bool isWithinPeriod =
            currentDate >= StartDate &&
            currentDate < EndDate;

        bool hasValidStatus =
            Status == SubscriptionStatus.Active ||
            Status == SubscriptionStatus.Cancelled;

        return isWithinPeriod && hasValidStatus;
    }
}