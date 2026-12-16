using Billing.Domain.Enums;
using Billing.Domain.Exceptions;
using Billing.Domain.Shared;

namespace Billing.Domain.Entities;

public class Plan : BaseEntity
{
    public PlanType Type { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public decimal Price { get; private set; }

    public int DurationInDays { get; private set; }

    public bool IsActive { get; private set; } = true;

    public Plan(
        PlanType type,
        string name,
        string description,
        decimal price,
        int durationInDays)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("El nombre del plan es obligatorio.");

        if (price < 0)
            throw new DomainException("El precio del plan no puede ser negativo.");

        if (durationInDays < 0)
            throw new DomainException("La duración del plan no puede ser negativa.");

        if (type == PlanType.Free && price != 0)
            throw new DomainException("El plan Gratis no puede tener costo.");

        if (type == PlanType.Premium && price <= 0)
            throw new DomainException("El plan Premium debe tener un precio mayor que cero.");

        Type = type;
        Name = name;
        Description = description;
        Price = price;
        DurationInDays = durationInDays;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }
}