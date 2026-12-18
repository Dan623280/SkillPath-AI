using Learning.API.Security;
using Learning.Application.DTOs;
using Learning.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learning.API.Controllers;

[ApiController]
[Route("api/internal")]
public sealed class InternalSupportController : ControllerBase
{
    private readonly ICourseService _courseService;

    public InternalSupportController(ICourseService courseService)
    {
        _courseService = courseService;
    }

    /// <summary>18. Idempotent catalog index repair action authorized for Support.API after admin approval (RB-07).</summary>
    [HttpPost("courses/{id:guid}/reindex", Name = "18_ReindexCourseCatalog")]
    [AllowAnonymous]
    [InternalSupportAuthorize]
    [ProducesResponseType(typeof(CatalogReindexResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CatalogReindexResponseDto>> ReindexCourseCatalog(
        Guid id,
        [FromBody] CatalogReindexRequestDto request,
        CancellationToken cancellationToken)
    {
        var isInternalSupport = HttpContext.Items.TryGetValue(InternalSupportAuthorizeAttribute.InternalSupportItemKey, out var flag)
            && flag is true;
        var actor = isInternalSupport ? null : HttpContext.GetRequiredActor();

        var result = await _courseService.ReindexCourseCatalogAsync(
            id,
            request,
            actor,
            isInternalSupport,
            cancellationToken);

        return Ok(result);
    }
}
