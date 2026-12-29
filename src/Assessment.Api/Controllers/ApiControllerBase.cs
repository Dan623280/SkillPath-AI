using System.Security.Claims;
using Assessment.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Assessment.Api.Controllers;

[ApiController]
[Authorize]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>
    /// Usuario autenticado. El id sale SIEMPRE del claim <c>sub</c> del JWT (nunca del body);
    /// el middleware JWT ya garantiza que <c>sub</c> es un Guid y que <c>role</c> es válido.
    /// </summary>
    protected UserContext CurrentUser
    {
        get
        {
            var sub = User.FindFirstValue("sub") ?? throw new UnauthorizedAccessException("Token sin 'sub'.");
            var role = User.FindFirstValue("role") ?? throw new UnauthorizedAccessException("Token sin 'role'.");
            var header = Request.Headers.Authorization.ToString();
            var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : null;
            return new UserContext(Guid.Parse(sub), role, token);
        }
    }

    protected const string StaffRoles = Roles.Profesor + "," + Roles.Administrador;
}
