using Billing.Application.DTOs.Plans;
using Billing.Application.Interfaces.Repositories;

namespace Billing.Application.UseCases.Plans;

public class GetAvailablePlansUseCase
{
    private readonly IPlanRepository _planRepository;

    public GetAvailablePlansUseCase(IPlanRepository planRepository)
    {
        _planRepository = planRepository;
    }

    public async Task<IEnumerable<PlanResponseDto>> ExecuteAsync()
    {
        var plans = await _planRepository.GetActiveAsync();

        return plans.Select(plan => new PlanResponseDto
        {
            Id = plan.Id,
            Type = plan.Type,
            Name = plan.Name,
            Description = plan.Description,
            Price = plan.Price,
            DurationInDays = plan.DurationInDays,
            IsActive = plan.IsActive
        });
    }
}