using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Contracts;
using ComplaintsAPI.Domain.Complaints;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ComplaintsAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/complaints")]
public sealed class ComplaintsController(RegisterComplaint registerComplaint, ListComplaints listComplaints)
    : ControllerBase
{
    private const string ReporterRoles = "Alumno,Profesor";
    private Guid ReporterUserId => Guid.Parse(User.FindFirst("sub")!.Value);

    [HttpPost]
    [Authorize(Roles = ReporterRoles)]
    [ProducesResponseType<Complaint>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Complaint>> Create(
        CreateComplaintRequest request, CancellationToken cancellationToken)
    {
        var result = await registerComplaint.ExecuteAsync(
            ReporterUserId, request.Kind, request.Description, request.CourseId, cancellationToken);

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
            ReporterUserId, page.Offset, page.Limit, cancellationToken));
    }

    [HttpGet]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<IReadOnlyList<Complaint>>> GetForAdministration(
        [FromQuery] ComplaintPageQuery page, CancellationToken cancellationToken)
    {
        return Ok(await listComplaints.ForAdministrationAsync(page.Offset, page.Limit, cancellationToken));
    }
}
