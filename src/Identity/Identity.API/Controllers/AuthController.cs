using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SkillPath.Identity.Application;

namespace SkillPath.Identity.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Authorize]
public sealed class AuthController(IdentityService identity) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<UserResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        var user = await identity.RegisterAsync(request, ct);
        return Created($"/api/users/{user.UserId}", user);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType<AccessTokenResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AccessTokenResponse>> Login(LoginRequest request, CancellationToken ct)
        => Ok(await identity.LoginAsync(request, ct));

    [HttpPost("logout")]
    public IActionResult Logout() => NoContent(); // Angular descarta el token; expira en 15 minutos.

    [HttpGet("me")]
    public async Task<ActionResult<UserResponse>> Me(CancellationToken ct)
        => Ok(await identity.GetAsync(User.UserId(), ct));

    [HttpPatch("me")]
    public async Task<ActionResult<UserResponse>> UpdateMe(UpdateProfileRequest request, CancellationToken ct)
        => Ok(await identity.UpdateProfileAsync(User.UserId(), request, ct));
}

internal static class PrincipalExtensions
{
    public static Guid UserId(this ClaimsPrincipal principal)
        => Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id
            : throw new IdentityException(401, "Identidad inválida.");
}
