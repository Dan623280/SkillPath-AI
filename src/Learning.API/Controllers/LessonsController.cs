using Learning.API.Security;
using Learning.Application.DTOs;
using Learning.Application.Interfaces;
using Learning.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learning.API.Controllers;

[ApiController]
[Route("api/lessons")]
public sealed class LessonsController : ControllerBase
{
    private readonly ICurriculumService _curriculumService;

    public LessonsController(ICurriculumService curriculumService)
    {
        _curriculumService = curriculumService;
    }

    /// <summary>13. Authorized access to full lesson content, resources, and module methodology (Frontend, Assessment, Tutors).</summary>
    [HttpGet("{id:guid}", Name = "13_GetAuthorizedLesson")]
    [Authorize(Roles = RoleNames.AnyAuthenticated)]
    [ProducesResponseType(typeof(LessonContentResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<LessonContentResponseDto>> GetAuthorizedLesson(Guid id, CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var content = await _curriculumService.GetAuthorizedLessonAsync(id, actor, cancellationToken);
        return Ok(content);
    }

    /// <summary>14. Updates an existing lesson's content, code example, or order (owning Teacher or Administrator).</summary>
    [HttpPut("{id:guid}", Name = "14_UpdateLesson")]
    [Authorize(Roles = RoleNames.TeacherOrAdmin)]
    [ProducesResponseType(typeof(LessonSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LessonSummaryDto>> UpdateLesson(
        Guid id,
        [FromBody] UpdateLessonRequestDto request,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var updated = await _curriculumService.UpdateLessonAsync(id, request, actor, cancellationToken);
        return Ok(updated);
    }

    /// <summary>15. Adds an ordered educational resource (Text, Code, or Link) to a lesson.</summary>
    [HttpPost("{id:guid}/resources", Name = "15_AddResource")]
    [Authorize(Roles = RoleNames.TeacherOrAdmin)]
    [ProducesResponseType(typeof(ResourceResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ResourceResponseDto>> AddResource(
        Guid id,
        [FromBody] CreateResourceRequestDto request,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var created = await _curriculumService.AddResourceAsync(id, request, actor, cancellationToken);
        return Created($"/api/resources/{created.Id}", created);
    }
}
