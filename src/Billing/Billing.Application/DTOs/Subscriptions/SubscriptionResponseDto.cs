using Billing.Domain.Enums;

namespace Billing.Application.DTOs.Subscriptions;

public class SubscriptionResponseDto
{
    public Guid Id { get; set; }

    public Guid PlanId { get; set; }

    public string PlanName { get; set; } = string.Empty;

    public SubscriptionStatus Status { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public DateTime? CancelledAt { get; set; }

    public bool HasPremiumAccess { get; set; }
}