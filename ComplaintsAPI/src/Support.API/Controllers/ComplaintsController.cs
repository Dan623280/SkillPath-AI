using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Contracts;
using ComplaintsAPI.Domain.Complaints;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ComplaintsAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/complaints")]
public sealed class ComplaintsController(RegisterComplaint registerComplaint, ListComplaints listComplaints,
    ClassifyComplaint classifyComplaint, ReadComplaintHistory readHistory, ChangeComplaintStatus changeStatus)
    : ControllerBase
{
    private const string ReporterRoles = "Alumno,Profesor";
    private Guid CurrentUserId => Guid.Parse(User.FindFirst("sub")!.Value);

    [HttpPost]
    [EndpointSummary("Registrar una incidencia")]
    [EndpointDescription("Requiere título, descripción y funcionalidad afectada. El título y la funcionalidad admiten hasta 120 caracteres. Guarda el reporte antes de consultar a la IA.")]
    [Authorize(Roles = ReporterRoles)]
    [ProducesResponseType<Complaint>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Complaint>> Create(
        CreateComplaintRequest request, CancellationToken cancellationToken)
    {
        var result = await registerComplaint.ExecuteAsync(
            CurrentUserId, request.Kind, request.Title, request.Description, request.AffectedFunctionality,
            request.CourseId, cancellationToken);

        if (result.Complaint is { } complaint)
        {
            return StatusCode(StatusCodes.Status201Created, complaint);
        }

        foreach (var (field, message) in result.Errors)
        {
            ModelState.AddModelError(field, message);
        }

        return ValidationProblem(ModelState);
    }

    [HttpGet("me")]
    [Authorize(Roles = ReporterRoles)]
    public async Task<ActionResult<IReadOnlyList<Complaint>>> GetMine(
        [FromQuery] ComplaintPageQuery page, CancellationToken cancellationToken)
    {
        return Ok(await listComplaints.ForReporterAsync(
            CurrentUserId, page.Offset, page.Limit, cancellationToken));
    }

    [HttpGet]
    [EndpointSummary("Consultar la bandeja administrativa")]
    [EndpointDescription("Permite filtrar por estado, tipo y prioridad. Incluye En atención y Resuelta.")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<IReadOnlyList<Complaint>>> GetForAdministration(
        [FromQuery] ComplaintPageQuery page, [FromQuery] string? status, [FromQuery] string? kind,
        [FromQuery] string? priority, CancellationToken cancellationToken)
    {
        if (status is not null && !ComplaintStatuses.IsKnown(status))
            ModelState.AddModelError(nameof(status), "Selecciona Recibida, Clasificada, Revisión manual, En atención o Resuelta.");
        if (kind is not (null or "Queja" or "Reclamo"))
            ModelState.AddModelError(nameof(kind), "Selecciona Queja o Reclamo.");
        if (priority is not null && !ClassifyComplaint.IsPriority(priority))
            ModelState.AddModelError(nameof(priority), "Selecciona Baja, Media o Alta.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        return Ok(await listComplaints.ForAdministrationAsync(page.Offset, page.Limit,
            new ComplaintFilter(status, kind, priority), cancellationToken));
    }

    [HttpPost("{id:guid}/classifications")]
    [EndpointSummary("Confirmar o corregir una clasificación")]
    [EndpointDescription("Guarda la decisión del administrador. Al corregir una incidencia en revisión, deja un evento visible para el autor.")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<Classification>> Classify(Guid id, ClassifyComplaintRequest request,
        CancellationToken cancellationToken)
    {
        var result = await classifyComplaint.ExecuteAsync(id, CurrentUserId, request.Module, request.Priority,
            cancellationToken);
        return result.Outcome switch
        {
            ClassificationOutcome.Saved => StatusCode(StatusCodes.Status201Created, result.Classification),
            ClassificationOutcome.NotFound => NotFound(),
            ClassificationOutcome.StateConflict => Problem(statusCode: StatusCodes.Status409Conflict,
                title: "El estado actual de la incidencia no permite clasificarla."),
            _ => BadRequest(new ProblemDetails { Status = 400, Title = "Selecciona un módulo y una prioridad válidos." }),
        };
    }

    [HttpPatch("{id:guid}/status")]
    [EndpointSummary("Actualizar el estado de atención")]
    [EndpointDescription("Administración puede iniciar la atención y luego resolver la incidencia. Al resolver, explica qué se hizo (hasta 2000 caracteres). La explicación y la fecha se muestran en el historial del autor.")]
    [Authorize(Roles = "Administrador")]
    [ProducesResponseType<Complaint>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Complaint>> UpdateStatus(Guid id, ChangeComplaintStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await changeStatus.ExecuteAsync(id, CurrentUserId, request.Status, request.Resolution, cancellationToken);
        if (result.Outcome is StatusChangeOutcome.InvalidStatus or StatusChangeOutcome.InvalidResolution)
        {
            var field = result.Outcome == StatusChangeOutcome.InvalidStatus ? "status" : "resolution";
            ModelState.AddModelError(field, result.Error!);
            return ValidationProblem(ModelState);
        }

        return result.Outcome switch
        {
            StatusChangeOutcome.Saved => Ok(result.Complaint),
            StatusChangeOutcome.NotFound => NotFound(),
            _ => Problem(statusCode: StatusCodes.Status409Conflict,
                title: "El estado actual de la incidencia no permite este cambio."),
        };
    }

    [HttpGet("{id:guid}/history")]
    [EndpointSummary("Consultar el historial de una incidencia")]
    [EndpointDescription("El autor ve los cambios de estado y la explicación de la resolución. Administración también puede consultar el responsable y los detalles de clasificación.")]
    [Authorize(Roles = ReporterRoles + ",Administrador")]
    public async Task<ActionResult<IReadOnlyList<ComplaintHistoryEntry>>> GetHistory(Guid id,
        CancellationToken cancellationToken)
    {
        var reporterId = User.IsInRole("Administrador") ? (Guid?)null : CurrentUserId;
        var history = await readHistory.ExecuteAsync(id, reporterId, cancellationToken);
        return history is null ? NotFound() : Ok(history);
    }
}
