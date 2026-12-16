using Billing.Application.DTOs.Plans;
using Billing.Application.Interfaces.Repositories;

namespace Billing.Application.UseCases.Plans;

public class GetPlanByIdUseCase
{
    private readonly IPlanRepository _planRepository;

    public GetPlanByIdUseCase(IPlanRepository planRepository)
    {
        _planRepository = planRepository;
    }

    public async Task<PlanResponseDto> ExecuteAsync(Guid planId)
    {
        if (planId == Guid.Empty)
            throw new ArgumentException(
                "El identificador del plan no es válido.",
                nameof(planId));

        var plan = await _planRepository.GetByIdAsync(planId);

        if (plan is null)
            throw new KeyNotFoundException("El plan solicitado no existe.");

        return new PlanResponseDto
        {
            Id = plan.Id,
            Type = plan.Type,
            Name = plan.Name,
            Description = plan.Description,
            Price = plan.Price,
            DurationInDays = plan.DurationInDays,
            IsActive = plan.IsActive
        };
    }
}