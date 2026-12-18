using Learning.API.Security;
using Learning.Application.DTOs;
using Learning.Application.Interfaces;
using Learning.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learning.API.Controllers;

[ApiController]
[Route("api/resources")]
public sealed class ResourcesController : ControllerBase
{
    private readonly ICurriculumService _curriculumService;

    public ResourcesController(ICurriculumService curriculumService)
    {
        _curriculumService = curriculumService;
    }

    /// <summary>16. Updates an existing educational resource and its order (owning Teacher or Administrator).</summary>
    [HttpPut("{id:guid}", Name = "16_UpdateResource")]
    [Authorize(Roles = RoleNames.TeacherOrAdmin)]
    [ProducesResponseType(typeof(ResourceResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ResourceResponseDto>> UpdateResource(
        Guid id,
        [FromBody] UpdateResourceRequestDto request,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var updated = await _curriculumService.UpdateResourceAsync(id, request, actor, cancellationToken);
        return Ok(updated);
    }
}
