using Billing.Application.DTOs.Subscriptions;
using Billing.Application.UseCases.Subscriptions;
using Microsoft.AspNetCore.Mvc;

namespace Billing.API.Controllers;

[ApiController]
[Route("api/[controller]")]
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
    public async Task<IActionResult> ActivateSubscription(
        [FromBody] ActivateSubscriptionRequestDto request,
        CancellationToken cancellationToken)
    {
        // Temporal: posteriormente obtendremos el usuario desde JWT.
        Guid userId = Guid.NewGuid();

        var subscription = await _activateSubscriptionUseCase.ExecuteAsync(
            userId,
            request,
            cancellationToken);

        return Ok(subscription);
    }

    // Cancelar la suscripción Premium.
    [HttpPost("cancel")]
    public async Task<IActionResult> CancelSubscription(
        CancellationToken cancellationToken)
    {
        // Temporal: posteriormente obtendremos el usuario desde JWT.
        Guid userId = Guid.NewGuid();

        var subscription = await _cancelSubscriptionUseCase.ExecuteAsync(
            userId,
            cancellationToken);

        return Ok(subscription);
    }

    // Consultar la suscripción actual.
    [HttpGet("current")]
    public async Task<IActionResult> GetCurrentSubscription()
    {
        // Temporal: posteriormente obtendremos el usuario desde JWT.
        Guid userId = Guid.NewGuid();

        var subscription =
            await _getCurrentSubscriptionUseCase.ExecuteAsync(userId);

        if (subscription is null)
            return NotFound("El usuario no tiene una suscripción vigente.");

        return Ok(subscription);
    }

    // Consultar el historial de suscripciones.
    [HttpGet("history")]
    public async Task<IActionResult> GetSubscriptionHistory()
    {
        // Temporal: posteriormente obtendremos el usuario desde JWT.
        Guid userId = Guid.NewGuid();

        var history =
            await _getSubscriptionHistoryUseCase.ExecuteAsync(userId);

        return Ok(history);
    }

    // Consultar si el usuario tiene acceso Premium.
    [HttpGet("access")]
    public async Task<IActionResult> GetSubscriptionAccess()
    {
        // Temporal: posteriormente obtendremos el usuario desde JWT.
        Guid userId = Guid.NewGuid();

        var access =
            await _getSubscriptionAccessUseCase.ExecuteAsync(userId);

        return Ok(access);
    }
}