using Billing.Application.UseCases.Administration;
using Billing.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Billing.API.Controllers;

[ApiController]
[Route("api/admin/subscriptions")]
[Authorize(Roles = "Administrador")]
public class AdminSubscriptionsController : ControllerBase
{
    private readonly GetAllSubscriptionsUseCase _getAllSubscriptionsUseCase;
    private readonly GetSubscriptionsByStatusUseCase _getSubscriptionsByStatusUseCase;

    public AdminSubscriptionsController(
        GetAllSubscriptionsUseCase getAllSubscriptionsUseCase,
        GetSubscriptionsByStatusUseCase getSubscriptionsByStatusUseCase)
    {
        _getAllSubscriptionsUseCase = getAllSubscriptionsUseCase;
        _getSubscriptionsByStatusUseCase = getSubscriptionsByStatusUseCase;
    }

    // Consultar todas las suscripciones.
    [HttpGet]
    public async Task<IActionResult> GetAllSubscriptions()
    {
        var subscriptions =
            await _getAllSubscriptionsUseCase.ExecuteAsync();

        return Ok(subscriptions);
    }

    // Consultar suscripciones filtradas por estado.
    [HttpGet("status/{status}")]
    public async Task<IActionResult> GetSubscriptionsByStatus(
        SubscriptionStatus status)
    {
        if (!Enum.IsDefined(typeof(SubscriptionStatus), status))
            return BadRequest("El estado de suscripción indicado no es válido.");

        var subscriptions =
            await _getSubscriptionsByStatusUseCase.ExecuteAsync(status);

        return Ok(subscriptions);
    }
}