using ComplaintsAPI.Application.Complaints;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ComplaintsAPI.Controllers;

public sealed record RepairExecutionRequest(string? ResolutionContext = null);

[ApiController]
[Authorize(Policy = RepairProposalsController.AdministrationPolicy)]
[Route("api/complaints/{id:guid}/proposals/{proposalId:guid}/execution")]
public sealed class RepairExecutionsController(ExecuteRepair execute) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Ejecutar una reparación autorizada")]
    [EndpointDescription("Ejecuta la operación predefinida asociada a la aprobación. Devuelve el resultado verificado o la derivación a revisión manual. Acepta contexto opcional visible al solicitante si se verifica la reparación. Un reintento devuelve el registro existente.")]
    [ProducesResponseType<RepairExecutionResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<RepairExecutionResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RepairExecutionResult>> Create(Guid id, Guid proposalId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RepairExecutionRequest? request,
        CancellationToken cancellationToken)
    {
        var administratorId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await execute.ExecuteAsync(id, proposalId, administratorId, cancellationToken, request?.ResolutionContext);
        if (result.Outcome == RepairExecutionOutcome.InvalidContext)
        {
            ModelState.AddModelError("resolutionContext",
                $"El contexto de la resolución admite hasta {ExecuteRepair.MaxResolutionContextLength} caracteres.");
            return ValidationProblem(ModelState);
        }

        return result.Outcome switch
        {
            RepairExecutionOutcome.Saved => StatusCode(StatusCodes.Status201Created, result),
            RepairExecutionOutcome.AlreadyRecorded => Ok(result),
            RepairExecutionOutcome.NotFound => NotFound(),
            _ => Problem(statusCode: StatusCodes.Status409Conflict,
                title: "Se requiere una incidencia En atención y una propuesta con operación autorizada."),
        };
    }
}
