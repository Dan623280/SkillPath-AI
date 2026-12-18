using Learning.API.Security;
using Learning.Application.DTOs;
using Learning.Application.Interfaces;
using Learning.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learning.API.Controllers;

[ApiController]
[Route("api/enrollments")]
public sealed class EnrollmentsController : ControllerBase
{
    private readonly IEnrollmentService _enrollmentService;

    public EnrollmentsController(IEnrollmentService enrollmentService)
    {
        _enrollmentService = enrollmentService;
    }

    /// <summary>17. Lists all courses in which the authenticated student is enrolled.</summary>
    [HttpGet("me", Name = "17_GetMyEnrollments")]
    [Authorize(Roles = RoleNames.Student)]
    [ProducesResponseType(typeof(IReadOnlyList<EnrollmentResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<EnrollmentResponseDto>>> GetMyEnrollments(CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var enrollments = await _enrollmentService.GetMyEnrollmentsAsync(actor, cancellationToken);
        return Ok(enrollments);
    }
}
