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
    ClassifyComplaint classifyComplaint, ReadComplaintHistory readHistory)
    : ControllerBase
{
    private const string ReporterRoles = "Alumno,Profesor";
    private Guid CurrentUserId => Guid.Parse(User.FindFirst("sub")!.Value);

    [HttpPost]
    [Authorize(Roles = ReporterRoles)]
    [ProducesResponseType<Complaint>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Complaint>> Create(
        CreateComplaintRequest request, CancellationToken cancellationToken)
    {
        var result = await registerComplaint.ExecuteAsync(
            CurrentUserId, request.Kind, request.Description, request.CourseId, cancellationToken);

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
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<IReadOnlyList<Complaint>>> GetForAdministration(
        [FromQuery] ComplaintPageQuery page, [FromQuery] string? status, [FromQuery] string? kind,
        [FromQuery] string? priority, CancellationToken cancellationToken)
    {
        if (status is not (null or ComplaintStatuses.Received or ComplaintStatuses.Classified))
            ModelState.AddModelError(nameof(status), "Selecciona Recibida o Clasificada.");
        if (kind is not (null or "Queja" or "Reclamo"))
            ModelState.AddModelError(nameof(kind), "Selecciona Queja o Reclamo.");
        if (priority is not null && !ClassifyComplaint.IsPriority(priority))
            ModelState.AddModelError(nameof(priority), "Selecciona Baja, Media o Alta.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        return Ok(await listComplaints.ForAdministrationAsync(page.Offset, page.Limit,
            new ComplaintFilter(status, kind, priority), cancellationToken));
    }

    [HttpPost("{id:guid}/classifications")]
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

    [HttpGet("{id:guid}/history")]
    [Authorize(Roles = ReporterRoles + ",Administrador")]
    public async Task<ActionResult<IReadOnlyList<ComplaintHistoryEntry>>> GetHistory(Guid id,
        CancellationToken cancellationToken)
    {
        var reporterId = User.IsInRole("Administrador") ? (Guid?)null : CurrentUserId;
        var history = await readHistory.ExecuteAsync(id, reporterId, cancellationToken);
        return history is null ? NotFound() : Ok(history);
    }
}
