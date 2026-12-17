namespace Billing.Application.DTOs.Subscriptions;

public class SubscriptionAccessResponseDto
{
    public Guid UserId { get; set; }

    public string Plan { get; set; } = "Free";

    public bool HasPremium { get; set; }
}