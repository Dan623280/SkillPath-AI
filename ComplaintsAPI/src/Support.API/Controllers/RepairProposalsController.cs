using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ComplaintsAPI.Controllers;

[ApiController]
[Authorize(Policy = RepairProposalsController.AdministrationPolicy)]
[Route("api/complaints/{id:guid}/proposals")]
public sealed class RepairProposalsController(GenerateRepairProposal generate, ReviewRepairProposals review) : ControllerBase
{
    public const string AdministrationPolicy = "RepairProposalAdministration";

    private Guid CurrentUserId => Guid.Parse(User.FindFirst("sub")!.Value);

    [HttpGet]
    [EndpointSummary("Consultar las propuestas de solución")]
    [EndpointDescription("Devuelve las versiones de la propuesta y su decisión para administración.")]
    [ProducesResponseType<IReadOnlyList<RepairProposalReview>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RepairProposalReview>>> List(Guid id, CancellationToken cancellationToken)
    {
        var proposals = await review.ListAsync(id, cancellationToken);
        return proposals is null ? NotFound() : Ok(proposals);
    }

    [HttpPost("{proposalId:guid}/decision")]
    [EndpointSummary("Registrar la decisión de un administrador")]
    [EndpointDescription("Decide sobre una propuesta Pendiente de una incidencia En atención. Las decisiones son Aprobada, Rechazada y Revisión humana. Las dos últimas requieren motivo. Para autorizar una reparación automática indica la operación permitida y el UUID exacto del curso asociado.")]
    [ProducesResponseType<RepairProposalReview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RepairProposalReview>> Decide(Guid id, Guid proposalId, RepairDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await review.DecideAsync(id, proposalId, CurrentUserId, request.Decision, request.Reason, cancellationToken, request.Operation, request.TargetCourseId);
        if (result.Outcome == RepairDecisionOutcome.Invalid)
        {
            ModelState.AddModelError(result.ErrorField!, result.Error!);
            return ValidationProblem(ModelState);
        }

        return result.Outcome switch
        {
            RepairDecisionOutcome.Saved => Ok(result.Review),
            RepairDecisionOutcome.NotFound => NotFound(),
            _ => Problem(statusCode: StatusCodes.Status409Conflict,
                title: "La propuesta debe estar Pendiente, la incidencia En atención y el curso indicado debe coincidir con el asociado."),
        };
    }

    [HttpPost]
    [EndpointSummary("Generar una propuesta de solución con IA")]
    [EndpointDescription("Genera diagnóstico, propuesta, alcance, riesgo y evidencia para una incidencia En atención. Guarda una propuesta Pendiente. Requiere el rol Administrador.")]
    [ProducesResponseType<RepairProposal>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RepairProposal>> Create(Guid id, CancellationToken cancellationToken)
    {
        var result = await generate.ExecuteAsync(id, CurrentUserId, cancellationToken);
        return result.Outcome switch
        {
            ProposalOutcome.Saved => StatusCode(StatusCodes.Status201Created, result.Proposal),
            ProposalOutcome.NotFound => NotFound(),
            ProposalOutcome.Conflict => Problem(statusCode: StatusCodes.Status409Conflict,
                title: "La incidencia debe estar En atención y sin propuestas pendientes o aprobadas."),
            _ => Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "No se pudo generar una propuesta válida con el proveedor de IA."),
        };
    }
}
