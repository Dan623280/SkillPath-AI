using Billing.Application.DTOs.Plans;
using Billing.Application.UseCases.Plans;
using Microsoft.AspNetCore.Mvc;

namespace Billing.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PlansController : ControllerBase
{
    private readonly GetAvailablePlansUseCase _getAvailablePlansUseCase;
    private readonly GetPlanByIdUseCase _getPlanByIdUseCase;
    private readonly CreatePlanUseCase _createPlanUseCase;

    public PlansController(
        GetAvailablePlansUseCase getAvailablePlansUseCase,
        GetPlanByIdUseCase getPlanByIdUseCase,
        CreatePlanUseCase createPlanUseCase)
    {
        _getAvailablePlansUseCase = getAvailablePlansUseCase;
        _getPlanByIdUseCase = getPlanByIdUseCase;
        _createPlanUseCase = createPlanUseCase;
    }

    // Consultar todos los planes activos.
    [HttpGet]
    public async Task<IActionResult> GetAvailablePlans()
    {
        var plans = await _getAvailablePlansUseCase.ExecuteAsync();

        return Ok(plans);
    }

    // Consultar un plan por su identificador.
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetPlanById(Guid id)
    {
        var plan = await _getPlanByIdUseCase.ExecuteAsync(id);

        return Ok(plan);
    }

    // Crear un nuevo plan.
    [HttpPost]
    public async Task<IActionResult> CreatePlan(
        [FromBody] CreatePlanRequestDto request,
        CancellationToken cancellationToken)
    {
        var plan = await _createPlanUseCase.ExecuteAsync(
            request,
            cancellationToken);

        return CreatedAtAction(
            nameof(GetPlanById),
            new { id = plan.Id },
            plan);
    }
}