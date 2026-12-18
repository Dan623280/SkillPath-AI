using Learning.API.Security;
using Learning.Application.DTOs;
using Learning.Application.Interfaces;
using Learning.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learning.API.Controllers;

[ApiController]
[Route("api/modules")]
public sealed class ModulesController : ControllerBase
{
    private readonly ICurriculumService _curriculumService;

    public ModulesController(ICurriculumService curriculumService)
    {
        _curriculumService = curriculumService;
    }

    /// <summary>11. Updates an existing module, its order, and its reusable methodology template (enforces RB-12 on published courses).</summary>
    [HttpPut("{id:guid}", Name = "11_UpdateModule")]
    [Authorize(Roles = RoleNames.TeacherOrAdmin)]
    [ProducesResponseType(typeof(ModuleDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ModuleDetailDto>> UpdateModule(
        Guid id,
        [FromBody] UpdateModuleRequestDto request,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var updated = await _curriculumService.UpdateModuleAsync(id, request, actor, cancellationToken);
        return Ok(updated);
    }

    /// <summary>12. Adds an ordered lesson to a module (owning Teacher or Administrator).</summary>
    [HttpPost("{id:guid}/lessons", Name = "12_AddLesson")]
    [Authorize(Roles = RoleNames.TeacherOrAdmin)]
    [ProducesResponseType(typeof(LessonSummaryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LessonSummaryDto>> AddLesson(
        Guid id,
        [FromBody] CreateLessonRequestDto request,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var created = await _curriculumService.AddLessonAsync(id, request, actor, cancellationToken);
        return Created($"/api/lessons/{created.Id}", created);
    }
}
