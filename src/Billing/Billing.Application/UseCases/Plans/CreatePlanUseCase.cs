using Billing.Application.DTOs.Plans;
using Billing.Application.Interfaces;
using Billing.Application.Interfaces.Repositories;
using Billing.Domain.Entities;

namespace Billing.Application.UseCases.Plans;

public class CreatePlanUseCase
{
    private readonly IPlanRepository _planRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CreatePlanUseCase(
        IPlanRepository planRepository,
        IUnitOfWork unitOfWork)
    {
        _planRepository = planRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<PlanResponseDto> ExecuteAsync(
        CreatePlanRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        // Verificar si ya existe un plan del mismo tipo.
        var existingPlan = await _planRepository.GetByTypeAsync(request.Type);

        if (existingPlan is not null)
            throw new InvalidOperationException(
                $"Ya existe un plan de tipo {request.Type}.");

        // Crear el nuevo plan.
        var plan = new Plan(
            request.Type,
            request.Name,
            request.Description,
            request.Price,
            request.DurationInDays);

        await _planRepository.AddAsync(plan);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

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