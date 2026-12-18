using Billing.Application.DTOs.Subscriptions;
using Billing.Application.UseCases.Subscriptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Billing.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SubscriptionsController : ControllerBase
{
    private readonly ActivateSubscriptionUseCase _activateSubscriptionUseCase;
    private readonly CancelSubscriptionUseCase _cancelSubscriptionUseCase;
    private readonly GetCurrentSubscriptionUseCase _getCurrentSubscriptionUseCase;
    private readonly GetSubscriptionHistoryUseCase _getSubscriptionHistoryUseCase;
    private readonly GetSubscriptionAccessUseCase _getSubscriptionAccessUseCase;

    public SubscriptionsController(
        ActivateSubscriptionUseCase activateSubscriptionUseCase,
        CancelSubscriptionUseCase cancelSubscriptionUseCase,
        GetCurrentSubscriptionUseCase getCurrentSubscriptionUseCase,
        GetSubscriptionHistoryUseCase getSubscriptionHistoryUseCase,
        GetSubscriptionAccessUseCase getSubscriptionAccessUseCase)
    {
        _activateSubscriptionUseCase = activateSubscriptionUseCase;
        _cancelSubscriptionUseCase = cancelSubscriptionUseCase;
        _getCurrentSubscriptionUseCase = getCurrentSubscriptionUseCase;
        _getSubscriptionHistoryUseCase = getSubscriptionHistoryUseCase;
        _getSubscriptionAccessUseCase = getSubscriptionAccessUseCase;
    }

    // Activar una suscripción Premium mediante pago simulado.
    [HttpPost("activate")]
    [Authorize(Roles = "Alumno")]
    public async Task<IActionResult> ActivateSubscription(
        [FromBody] ActivateSubscriptionRequestDto request,
        CancellationToken cancellationToken)
    {
        Guid? userId = GetAuthenticatedUserId();

        if (userId is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Usuario no autenticado",
                Detail = "No se pudo identificar al usuario autenticado."
            });
        }

        var subscription = await _activateSubscriptionUseCase.ExecuteAsync(
            userId.Value,
            request,
            cancellationToken);

        return Ok(subscription);
    }

    // Cancelar la suscripción Premium.
    [HttpPost("cancel")]
    [Authorize(Roles = "Alumno")]
    public async Task<IActionResult> CancelSubscription(
        CancellationToken cancellationToken)
    {
        Guid? userId = GetAuthenticatedUserId();

        if (userId is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Usuario no autenticado",
                Detail = "No se pudo identificar al usuario autenticado."
            });
        }

        var subscription = await _cancelSubscriptionUseCase.ExecuteAsync(
            userId.Value,
            cancellationToken);

        return Ok(subscription);
    }

    // Consultar la suscripción actual.
    [HttpGet("current")]
    [Authorize(Roles = "Alumno")]
    public async Task<IActionResult> GetCurrentSubscription()
    {
        Guid? userId = GetAuthenticatedUserId();

        if (userId is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Usuario no autenticado",
                Detail = "No se pudo identificar al usuario autenticado."
            });
        }

        var subscription =
            await _getCurrentSubscriptionUseCase.ExecuteAsync(userId.Value);

        if (subscription is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Suscripción no encontrada",
                Detail = "El usuario no tiene una suscripción vigente."
            });
        }

        return Ok(subscription);
    }

    // Consultar el historial de suscripciones.
    [HttpGet("history")]
    [Authorize(Roles = "Alumno")]
    public async Task<IActionResult> GetSubscriptionHistory()
    {
        Guid? userId = GetAuthenticatedUserId();

        if (userId is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Usuario no autenticado",
                Detail = "No se pudo identificar al usuario autenticado."
            });
        }

        var history =
            await _getSubscriptionHistoryUseCase.ExecuteAsync(userId.Value);

        return Ok(history);
    }

    // Consultar el acceso Premium del usuario autenticado.
    // Disponible para Alumno, Profesor y Administrador.
    [HttpGet("access")]
    public async Task<IActionResult> GetSubscriptionAccess()
    {
        Guid? userId = GetAuthenticatedUserId();

        if (userId is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Usuario no autenticado",
                Detail = "No se pudo identificar al usuario autenticado."
            });
        }

        var access =
            await _getSubscriptionAccessUseCase.ExecuteAsync(userId.Value);

        return Ok(access);
    }

    // Obtener el identificador desde el claim "sub" del JWT.
    private Guid? GetAuthenticatedUserId()
    {
        string? userId = User.FindFirst("sub")?.Value;

        if (Guid.TryParse(userId, out Guid parsedUserId))
        {
            return parsedUserId;
        }

        return null;
    }
}