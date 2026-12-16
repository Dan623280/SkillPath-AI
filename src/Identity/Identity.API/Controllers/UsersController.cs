using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SkillPath.Identity.Application;

namespace SkillPath.Identity.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public sealed class UsersController(IdentityService identity) : ControllerBase
{
    private const string AdminRole = "Administrador";

    [HttpGet]
    [Authorize(Roles = AdminRole)]
    public async Task<ActionResult<UserPage>> List([FromQuery] string? search, [FromQuery] string? role,
        [FromQuery] bool? isActive, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
        => Ok(await identity.ListAsync(search, role, isActive, page, pageSize, ct));

    [HttpGet("{id:guid}")]
    [Authorize(Roles = AdminRole)]
    public async Task<ActionResult<UserResponse>> Get(Guid id, CancellationToken ct)
        => Ok(await identity.GetAsync(id, ct));

    [HttpGet("{id:guid}/status")]
    public async Task<ActionResult<StatusResponse>> GetStatus(Guid id, CancellationToken ct)
    {
        if (User.UserId() != id && !User.IsInRole(AdminRole)) return Forbid();
        return Ok(await identity.GetStatusAsync(id, ct));
    }

    [HttpPatch("{id:guid}/role")]
    [Authorize(Roles = AdminRole)]
    public async Task<ActionResult<UserResponse>> ChangeRole(Guid id, ChangeRoleRequest request, CancellationToken ct)
        => Ok(await identity.ChangeRoleAsync(User.UserId(), id, request, ct));

    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = AdminRole)]
    public async Task<ActionResult<UserResponse>> ChangeStatus(Guid id, ChangeStatusRequest request, CancellationToken ct)
        => Ok(await identity.ChangeStatusAsync(User.UserId(), id, request, ct));
}
