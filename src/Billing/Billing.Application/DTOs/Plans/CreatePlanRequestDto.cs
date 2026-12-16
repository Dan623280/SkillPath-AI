using Billing.Domain.Enums;

namespace Billing.Application.DTOs.Plans;

public class CreatePlanRequestDto
{
    public PlanType Type { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public int DurationInDays { get; set; }
}